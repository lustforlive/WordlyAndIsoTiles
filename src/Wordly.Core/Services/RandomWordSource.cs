namespace Wordly.Core.Services;

/// <summary>Слово из встроенного списка: текст, уровень CEFR, IPA и определение (если есть).</summary>
public class RandomWordCandidate
{
    public string Word { get; }
    public string Level { get; }
    public string Phonetic { get; }
    public string Definition { get; }

    public RandomWordCandidate(string word, string level, string phonetic, string definition)
    {
        Word = word;
        Level = level;
        Phonetic = phonetic;
        Definition = definition;
    }
}

/// <summary>
/// Встроенные списки частотных слов по языкам и уровням CEFR:
/// английский — CEFR-J Vocabulary Profile (Tono Laboratory, TUFS, свободное
/// использование с указанием авторства); немецкий/испанский/французский/
/// итальянский/португальский/турецкий — открытый датасет
/// Talhakasikci/cefr-vocabulary-dataset (свободно для учебных проектов).
/// Функция «Учить новое слово» выбирает случайное слово заданного уровня
/// изучаемого языка, которого ещё нет в словарике пользователя.
/// Списки слов хранятся в ресурсах приложения — база данных их не содержит.
/// </summary>
public class RandomWordSource
{
    private readonly Random _random;

    /// <summary>Порядок уровней CEFR от простого к сложному.</summary>
    public static readonly string[] LevelOrder = ["A1", "A2", "B1", "B2", "C1", "C2"];

    /// <summary>Языки, для которых встроены списки слов.</summary>
    public static readonly string[] Languages = ["en", "de", "es", "fr", "it", "pt", "tr"];

    /// <summary>Валидные значения уровня (null/any — без ограничения).</summary>
    public static bool IsValidLevel(string? level) =>
        level is null || level == "any" || LevelOrder.Contains(level.ToUpperInvariant());

    public RandomWordSource(Random? random = null) => _random = random ?? Random.Shared;

    /// <summary>Все слова языка (в нижнем регистре, без повторов).</summary>
    public IReadOnlyList<string> Words(string learningLanguage = "en") =>
        GetList(learningLanguage).Select(w => w.Word).ToArray();

    /// <summary>
    /// Ищет слово во встроенном списке языка (регистр не важен).
    /// Возвращает null, если слова в списке нет.
    /// </summary>
    public RandomWordCandidate? FindWord(string word, string learningLanguage = "en")
    {
        var lower = word.Trim().ToLowerInvariant();
        return GetList(learningLanguage).FirstOrDefault(w => w.Word == lower);
    }

    /// <summary>
    /// Возвращает случайное слово заданного уровня (и проще — для «B1» подходят
    /// A1, A2 и B1) на языке learningLanguage, которого нет среди knownWords.
    /// null — подходящих слов не осталось.
    /// </summary>
    public virtual RandomWordCandidate? GetRandomWord(
        IEnumerable<string> knownWords, string? level = null, string learningLanguage = "en")
    {
        ArgumentNullException.ThrowIfNull(knownWords);

        var known = new HashSet<string>(
            knownWords.Select(w => w.Trim().ToLowerInvariant()),
            StringComparer.Ordinal);

        var maxIndex = level is null or "any"
            ? LevelOrder.Length - 1
            : Array.IndexOf(LevelOrder, level.ToUpperInvariant()) is var idx && idx >= 0
                ? idx
                : LevelOrder.Length - 1; // неизвестный уровень — без ограничения

        var candidates = new List<RandomWordCandidate>();
        foreach (var word in GetList(learningLanguage))
        {
            if (known.Contains(word.Word)) continue;
            if (Array.IndexOf(LevelOrder, word.Level) > maxIndex) continue;
            candidates.Add(word);
        }

        return candidates.Count == 0 ? null : candidates[_random.Next(candidates.Count)];
    }

    // Списки слов по языкам загружаются один раз на процесс.

    private static readonly Dictionary<string, Lazy<List<RandomWordCandidate>>> _lists = new();

    private static List<RandomWordCandidate> GetList(string learningLanguage)
    {
        lock (_lists)
        {
            var key = learningLanguage.ToLowerInvariant();
            if (!_lists.TryGetValue(key, out var lazy))
            {
                lazy = new Lazy<List<RandomWordCandidate>>(() => LoadList(key));
                _lists[key] = lazy;
            }
            return lazy.Value;
        }
    }

    private static List<RandomWordCandidate> LoadList(string language)
    {
        var result = new List<RandomWordCandidate>();

        try
        {
            var assembly = typeof(RandomWordSource).Assembly;
            var file = language == "en" ? "cefr-words.txt" : $"cefr-{language}.txt";
            using var stream = assembly.GetManifestResourceStream($"Wordly.Core.Resources.{file}");
            if (stream == null) return result;

            using var reader = new StreamReader(stream);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith('#')) continue; // комментарий с атрибуцией

                var parts = line.Split('\t', StringSplitOptions.TrimEntries);
                if (parts.Length < 2) continue;

                var word = parts[0].ToLowerInvariant();
                var level = parts[1].ToUpperInvariant();
                if (!LevelOrder.Contains(level) || !word.All(char.IsLetterOrDigit)) continue;

                // для неанглийских языков дополнительно IPA и определение (колонки 3–4)
                var ipa = parts.Length > 2 ? parts[2] : string.Empty;
                var definition = parts.Length > 3 ? parts[3] : string.Empty;
                result.Add(new RandomWordCandidate(word, level, ipa, definition));
            }
        }
        catch
        {
            // ресурс недоступен — вернём пустой список
        }

        return result;
    }
}
