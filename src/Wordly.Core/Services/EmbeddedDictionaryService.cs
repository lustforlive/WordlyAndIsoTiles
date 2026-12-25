using System.Diagnostics;

namespace Wordly.Core.Services;

/// <summary>
/// Перевод по встроенным англо-иностранным словарям MUSE (Conneau et al., CC-BY-SA):
/// en-ru, en-de, en-es, en-fr, en-it, en-pt, en-tr, en-zh — мгновенно и офлайн.
/// Первый источник перевода для новых карточек. Если слова в словаре нет — null,
/// и цепочка переходит к сетевым API.
/// </summary>
public class EmbeddedDictionaryService : ITranslationApiService
{
    private sealed class DictionaryData
    {
        /// <summary>Слово изучаемого языка → варианты перевода на русский.</summary>
        public Dictionary<string, string> Forward { get; } = new(StringComparer.Ordinal);

        /// <summary>Русское слово (в нижнем регистре) → слова изучаемого языка.</summary>
        public Dictionary<string, List<string>> Reverse { get; } = new(StringComparer.Ordinal);
    }

    private static readonly Dictionary<string, Lazy<DictionaryData>> _dictionaries = new();
    private static readonly object _lock = new();

    public Task<string?> TranslateAsync(string englishWord, string learningLanguage)
    {
        var term = englishWord.Trim().ToLowerInvariant();
        if (term.Length == 0) return Task.FromResult<string?>(null);

        var dictionary = GetDictionary(learningLanguage).Forward;
        return Task.FromResult(dictionary.TryGetValue(term, out var translation) ? translation : null);
    }

    /// <summary>Есть ли слово во встроенном словаре изучаемого языка (точное совпадение).</summary>
    public bool HasWord(string word, string learningLanguage)
    {
        var term = word.Trim().ToLowerInvariant();
        return term.Length > 0 && GetDictionary(learningLanguage).Forward.ContainsKey(term);
    }

    /// <summary>
    /// Обратный поиск: слово на русском → слова изучаемого языка, у которых
    /// оно встречается среди вариантов перевода. Регистр и «ё/е» не важны.
    /// </summary>
    public Task<IReadOnlyList<string>> FindSourceWordsAsync(string russianWord, string learningLanguage)
    {
        var term = NormalizeRussian(russianWord);
        if (term.Length == 0) return Task.FromResult<IReadOnlyList<string>>([]);

        var reverse = GetDictionary(learningLanguage).Reverse;
        return Task.FromResult<IReadOnlyList<string>>(
            reverse.TryGetValue(term, out var words) ? words : []);
    }

    /// <summary>Загруженный словарь для языка (лениво, кэшируется на процесс).</summary>
    private static DictionaryData GetDictionary(string learningLanguage)
    {
        lock (_dictionaries)
        {
            var key = learningLanguage.ToLowerInvariant();
            if (!_dictionaries.TryGetValue(key, out var lazy))
            {
                lazy = new Lazy<DictionaryData>(() => LoadDictionary(key));
                _dictionaries[key] = lazy;
            }
            return lazy.Value;
        }
    }

    private static DictionaryData LoadDictionary(string learningLanguage)
    {
        var result = new DictionaryData();
        var file = learningLanguage.ToLowerInvariant() switch
        {
            "en" => "en-ru-dict.txt",           // английский → русский
            var l => $"{l}-ru-dict.txt"         // немецкий/испанский/… → русский (пивот через английский)
        };

        try
        {
            var assembly = typeof(EmbeddedDictionaryService).Assembly;
            using var stream = assembly.GetManifestResourceStream($"Wordly.Core.Resources.{file}");
            if (stream == null)
            {
                Debug.WriteLine($"EmbeddedDictionary: ресурс {file} не найден");
                return result;
            }

            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith('#')) continue; // комментарий с атрибуцией

                var parts = line.Split('\t', StringSplitOptions.TrimEntries);
                if (parts.Length != 2) continue;

                var word = parts[0].ToLowerInvariant();
                var variants = parts[1].Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(v => v.TrimEnd('.', '!', '?').Trim())
                    .Where(v => v.Length > 0 && !v.Equals(word, StringComparison.OrdinalIgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (word.Length < 2 || variants.Length == 0) continue;

                result.Forward[word] = string.Join(", ", variants);

                foreach (var variant in variants)
                {
                    var key = NormalizeRussian(variant);
                    if (key.Length == 0) continue;
                    if (!result.Reverse.TryGetValue(key, out var words))
                    {
                        words = [];
                        result.Reverse[key] = words;
                    }
                    if (!words.Contains(word, StringComparer.Ordinal))
                        words.Add(word);
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"EmbeddedDictionary: ошибка загрузки {file} — {ex.Message}");
        }

        return result;
    }

    private static string NormalizeRussian(string text) =>
        text.Trim().TrimEnd('.', '!', '?', ',', ';', ':').ToLowerInvariant().Replace('ё', 'е');
}
