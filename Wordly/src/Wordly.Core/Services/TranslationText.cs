namespace Wordly.Core.Services;

/// <summary>
/// Проверка «годности» перевода, полученного из API:
/// должен быть кириллический текст разумной длины.
/// Отсекает латинские транслитерации («chuvstvo goloda») и
/// служебные предупреждения MyMemory о квоте.
/// </summary>
public static class TranslationText
{
    public const int MaxLength = 80;

    /// <summary>Проверка перевода с учётом языка: русский — кириллица,
    /// китайский — иероглифы, остальные — латиница.</summary>
    public static bool IsValidForLanguage(string? translation, string language)
    {
        if (string.IsNullOrWhiteSpace(translation)) return false;
        if (translation.Length > MaxLength) return false;
        if (translation.StartsWith("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase)) return false;
        if (translation.Contains("NO QUERY SPECIFIED", StringComparison.OrdinalIgnoreCase)) return false;

        return language.ToLowerInvariant() switch
        {
            "ru" => HasCyrillic(translation),
            "zh" => HasCjk(translation),
            _ => HasLatin(translation)
        };
    }

    public static bool HasLatin(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Any(char.IsAsciiLetter);

    public static bool HasCjk(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        text.Any(c => c is >= '\u4E00' and <= '\u9FFF');

    /// <summary>Латинская транслитерация или пустая строка → перевод нужно ввести вручную.</summary>
    public static bool HasCyrillic(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Any(IsCyrillic);

    /// <summary>
    /// Проверка результата обратного перевода (русское слово → изучаемый язык):
    /// должен быть текст на целевом языке, без кириллицы и служебных предупреждений.
    /// </summary>
    public static bool IsValidReverseForLanguage(string? translation, string language)
    {
        if (string.IsNullOrWhiteSpace(translation)) return false;
        if (translation.Length > MaxLength) return false;
        if (translation.StartsWith("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase)) return false;
        if (translation.Contains("NO QUERY SPECIFIED", StringComparison.OrdinalIgnoreCase)) return false;
        if (HasCyrillic(translation)) return false;

        return language.ToLowerInvariant() switch
        {
            "zh" => HasCjk(translation),
            _ => HasLatin(translation)
        };
    }

    public static bool IsCyrillic(char c) =>
        c is >= 'а' and <= 'я' or 'ё' or >= 'А' and <= 'Я' or 'Ё';
}
