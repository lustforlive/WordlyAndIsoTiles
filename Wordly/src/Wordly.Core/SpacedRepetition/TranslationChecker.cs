namespace Wordly.Core.SpacedRepetition;

/// <summary>Итог проверки перевода: верно / верно с опечаткой / неверно.</summary>
public enum TranslationVerdict
{
    Correct,
    Typo,
    Wrong
}

/// <summary>Результат проверки ответа пользователя.</summary>
public class TranslationCheckResult
{
    public TranslationVerdict Verdict { get; }

    /// <summary>Вариант эталонного перевода, с которым сравнивали.</summary>
    public string MatchedAnswer { get; }

    /// <summary>Засчитывается ли ответ как правильный (верно или опечатка).</summary>
    public bool IsCorrect => Verdict != TranslationVerdict.Wrong;

    public TranslationCheckResult(TranslationVerdict verdict, string matchedAnswer)
    {
        Verdict = verdict;
        MatchedAnswer = matchedAnswer;
    }
}

/// <summary>
/// Проверка введённого пользователем русского перевода английского слова.
/// Эталон может содержать несколько вариантов через запятую, точку с запятую
/// или слеш: «дом, здание». Сравнение без учёта регистра, буквы ё/е равнозначны,
/// знаки препинания игнорируются. Небольшие опечатки засчитываются как верно
/// с пометкой (расстояние Левенштейна в пределах допуска).
/// </summary>
public static class TranslationChecker
{
    /// <summary>Проверить ответ пользователя по эталонному переводу.</summary>
    public static TranslationCheckResult Check(string? input, string translation)
    {
        var normalizedInput = Normalize(input);
        if (normalizedInput.Length == 0)
            return new TranslationCheckResult(TranslationVerdict.Wrong, string.Empty);

        var variants = SplitVariants(translation).Select(Normalize).Where(v => v.Length > 0).ToList();
        if (variants.Count == 0)
            return new TranslationCheckResult(TranslationVerdict.Wrong, string.Empty);

        // точное совпадение с любым вариантом
        foreach (var variant in variants)
            if (normalizedInput == variant)
                return new TranslationCheckResult(TranslationVerdict.Correct, variant);

        // допускаем опечатки: расстояние Левенштейна до 20% длины (но не меньше 1)
        foreach (var variant in variants)
        {
            var distance = LevenshteinDistance(normalizedInput, variant);
            var tolerance = Math.Max(1, variant.Length / 5);
            if (distance <= tolerance)
                return new TranslationCheckResult(TranslationVerdict.Typo, variant);
        }

        return new TranslationCheckResult(TranslationVerdict.Wrong, variants[0]);
    }

    /// <summary>Разделить эталон на варианты ответа (запятая, точка с запятой, слеш).</summary>
    public static string[] SplitVariants(string translation) =>
        (translation ?? string.Empty).Split([',', ';', '/'], StringSplitOptions.TrimEntries);

    /// <summary>
    /// Нормализация ответа: нижний регистр, ё → е, без пунктуации,
    /// пробелы схлопнуты. Пробел внутри фразы значим.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var chars = text.Trim()
            .ToLowerInvariant()
            .Replace('ё', 'е')
            .Where(c => !char.IsPunctuation(c))
            .ToArray();

        var result = new string(chars);
        // схлопываем повторяющиеся пробелы, оставшиеся от удалённой пунктуации
        while (result.Contains("  "))
            result = result.Replace("  ", " ");

        return result.Trim();
    }

    /// <summary>Расстояние Левенштейна (вставка/удаление/замена символа = 1).</summary>
    public static int LevenshteinDistance(string first, string second)
    {
        if (first.Length == 0) return second.Length;
        if (second.Length == 0) return first.Length;

        var previous = new int[second.Length + 1];
        var current = new int[second.Length + 1];

        for (var j = 0; j <= second.Length; j++)
            previous[j] = j;

        for (var i = 1; i <= first.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= second.Length; j++)
            {
                var substitution = previous[j - 1] + (first[i - 1] == second[j - 1] ? 0 : 1);
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), substitution);
            }
            (previous, current) = (current, previous);
        }

        return previous[second.Length];
    }
}
