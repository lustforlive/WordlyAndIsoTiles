using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Wordly.Gui.Services;

/// <summary>
/// Воспроизведение озвучки слов. Стратегия:
/// 1) mp3 из словарного API (сохранённая ссылка + стандартные шаблоны CDN);
/// 2) если файлы недоступны (CDN dictionaryapi.dev периодически чистит медиа)
///    — синтез речи средствами ОС: macOS — say, Windows — System.Speech,
///    Linux — espeak-ng. Работает офлайн для любого слова.
/// Файлы кэшируются во временной папке.
/// </summary>
public class AudioPlayerService(HttpClient http)
{
    private static readonly string CacheDir = Path.Combine(Path.GetTempPath(), "wordly-audio");
    private static readonly string TtsDir = Path.Combine(CacheDir, "tts");
    private const string MediaBaseUrl = "https://api.dictionaryapi.dev/media/pronunciations/en/";

    /// <summary>
    /// Озвучить слово: сначала mp3-файлы словарного API (для английского),
    /// затем синтез речи средствами ОС с голосом нужного языка.
    /// </summary>
    /// <param name="url">Аудио-ссылка из API (может быть пустой).</param>
    /// <param name="word">Слово — для шаблонов CDN и синтеза речи.</param>
    /// <param name="language">Код языка слова (en, de, …) — для выбора голоса TTS.</param>
    public async Task PlayAsync(string? url, string word, string? language = null)
    {
        var term = word.Trim();
        if (term.Length == 0) return;

        Directory.CreateDirectory(TtsDir);
        var lang = NormalizeLanguage(language);
        var isEnglish = lang is null or "en";

        // 1. mp3 со CDN (только для английского): сохранённая ссылка + шаблоны (-us/-uk)
        var candidates = new List<string>();
        if (isEnglish)
        {
            if (!string.IsNullOrWhiteSpace(url))
                candidates.Add(url);

            if (term.All(char.IsAsciiLetter))
            {
                candidates.Add($"{MediaBaseUrl}{Uri.EscapeDataString(term)}-us.mp3");
                candidates.Add($"{MediaBaseUrl}{Uri.EscapeDataString(term)}-uk.mp3");
            }
        }

        var mp3Failed = false;
        foreach (var candidate in candidates.Distinct())
        {
            try
            {
                var file = await DownloadToCacheAsync(candidate);
                PlayWithPlatformPlayer(file);
                return;
            }
            catch
            {
                mp3Failed = true; // 403/404/сеть — пробуем следующий вариант
            }
        }

        // 2. Синтез речи средствами ОС
        var ttsFile = await SynthesizeAsync(term, lang);
        try
        {
            PlayWithPlatformPlayer(ttsFile);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Озвучка недоступна (файлы CDN не отвечают) и синтез речи не удался: " + ex.Message,
                mp3Failed ? null : ex);
        }
    }

    /// <summary>Код языка в нижнем регистре (только буквы), либо null.</summary>
    private static string? NormalizeLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return null;
        var code = new string(language.Where(char.IsLetter).ToArray()).ToLowerInvariant();
        return code.Length == 0 ? null : code;
    }

    private async Task<string> DownloadToCacheAsync(string url)
    {
        var ext = Path.GetExtension(new Uri(url).AbsolutePath);
        if (string.IsNullOrEmpty(ext) || ext.Length > 5) ext = ".mp3";

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..16];
        var file = Path.Combine(CacheDir, hash + ext);

        if (!File.Exists(file))
        {
            var bytes = await http.GetByteArrayAsync(url); // 404/403 → исключение
            await File.WriteAllBytesAsync(file, bytes);
        }

        return file;
    }

    /// <summary>Синтез речи средствами ОС; возвращает путь к аудиофайлу.</summary>
    private async Task<string> SynthesizeAsync(string word, string? language)
    {
        Directory.CreateDirectory(TtsDir);
        var hash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{language ?? ""}:{word}")))[..16];

        if (OperatingSystem.IsMacOS())
        {
            // say создаёт AIFF; afplay проигрывает его без конвертации
            var file = Path.Combine(TtsDir, $"tts-{hash}.aiff");
            if (!File.Exists(file))
            {
                var psi = new ProcessStartInfo("/usr/bin/say")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                var voice = ResolveMacVoice(language);
                if (voice != null)
                {
                    psi.ArgumentList.Add("-v");
                    psi.ArgumentList.Add(voice);
                }
                psi.ArgumentList.Add("-o");
                psi.ArgumentList.Add(file);
                psi.ArgumentList.Add("--");
                psi.ArgumentList.Add(word);

                var say = Process.Start(psi);
                say?.WaitForExit();
            }

            if (File.Exists(file)) return file;
        }
        else if (OperatingSystem.IsWindows())
        {
            var file = Path.Combine(TtsDir, $"tts-{hash}.wav");
            if (!File.Exists(file))
            {
                var cultureFilter = language == null || language == "en"
                    ? string.Empty
                    : $"$v = $s.GetInstalledVoices() | Where-Object {{ $_.VoiceInfo.Culture.Name -like '{language}-*' }} | Select-Object -First 1; if ($v) {{ $s.SelectVoice($v.VoiceInfo.Name) }}; ";
                var script = "Add-Type -AssemblyName System.Speech; " +
                             "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer; " +
                             cultureFilter +
                             $"$s.SetOutputToWaveFile('{file}'); " +
                             $"$s.Speak('{word.Replace("'", "''")}'); $s.Dispose()";
                var ps = Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -Command \"{script}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                ps?.WaitForExit();
            }

            if (File.Exists(file)) return file;
        }
        else if (OperatingSystem.IsLinux())
        {
            var file = Path.Combine(TtsDir, $"tts-{hash}.wav");
            if (!File.Exists(file))
            {
                var psi = new ProcessStartInfo("espeak-ng")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                if (language != null && language != "en")
                {
                    psi.ArgumentList.Add("-v");
                    psi.ArgumentList.Add(language);
                }
                psi.ArgumentList.Add("-w");
                psi.ArgumentList.Add(file);
                psi.ArgumentList.Add(word);

                var espeak = Process.Start(psi);
                espeak?.WaitForExit();
            }

            if (File.Exists(file)) return file;
            throw new InvalidOperationException("Установите espeak-ng: sudo apt install espeak-ng");
        }

        throw new PlatformNotSupportedException("Синтез речи на этой платформе не поддерживается.");
    }

    private static readonly Dictionary<string, string?> MacVoiceCache = [];

    /// <summary>
    /// Подбирает голос macOS (`say -v ?`) для языка: первый голос с локалью de_DE, fr_FR и т.п.
    /// Для английского и если подходящего голоса нет — null (голос по умолчанию).
    /// </summary>
    private static string? ResolveMacVoice(string? language)
    {
        if (language is null or "en") return null;

        lock (MacVoiceCache)
        {
            if (MacVoiceCache.TryGetValue(language, out var cached)) return cached;

            string? voice = null;
            string? plainVoice = null;
            try
            {
                var psi = new ProcessStartInfo("/usr/bin/say", "-v ?")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                };
                var list = Process.Start(psi);
                if (list != null)
                {
                    var output = list.StandardOutput.ReadToEnd();
                    list.WaitForExit();

                    foreach (var rawLine in output.Split('\n'))
                    {
                        // формат строки: "Имя голоса    de_DE    # комментарий"
                        var line = rawLine.Split('#')[0].Trim();
                        if (line.Length == 0) continue;
                        var sep = line.LastIndexOfAny([' ', '\t']);
                        if (sep <= 0) continue;

                        var locale = line[(sep + 1)..].Trim();
                        if (locale.StartsWith(language + "_", StringComparison.OrdinalIgnoreCase) ||
                            locale.Equals(language, StringComparison.OrdinalIgnoreCase))
                        {
                            var name = line[..sep].Trim();
                            voice ??= name;
                            // предпочитаем обычные голоса (Anna, Monica…) экзотическим (Eddy (…))
                            if (!name.Contains('(') && !name.Contains(' '))
                            {
                                plainVoice = name;
                                break;
                            }
                        }
                    }
                }
            }
            catch
            {
                voice = null;
            }

            voice = plainVoice ?? voice;
            MacVoiceCache[language] = voice;
            return voice;
        }
    }

    private static void PlayWithPlatformPlayer(string file)
    {
        if (OperatingSystem.IsMacOS())
        {
            // afplay играет mp3 и aiff
            Process.Start(new ProcessStartInfo("/usr/bin/afplay", $"\"{file}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        else if (OperatingSystem.IsWindows())
        {
            var uri = new Uri(file).AbsoluteUri;
            var script = "Add-Type -AssemblyName PresentationCore; " +
                         "$p = New-Object System.Windows.Media.MediaPlayer; " +
                         $"$p.Open([Uri]'{uri}'); $p.Play(); Start-Sleep 8";
            Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -WindowStyle Hidden -Command \"{script}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        else if (OperatingSystem.IsLinux())
        {
            foreach (var (player, args) in new[]
                     {
                         ("mpv", $"--really-quiet --no-video \"{file}\""),
                         ("paplay", $"\"{file}\"")
                     })
            {
                try
                {
                    Process.Start(new ProcessStartInfo(player, args)
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    return;
                }
                catch
                {
                    // плеер не установлен — пробуем следующий
                }
            }

            throw new InvalidOperationException("Не найден аудиоплеер (mpv или paplay).");
        }
        else
        {
            throw new PlatformNotSupportedException("Аудио на этой платформе не поддерживается.");
        }
    }
}
