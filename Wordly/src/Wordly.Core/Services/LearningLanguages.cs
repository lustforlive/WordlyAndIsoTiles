namespace Wordly.Core.Services;

/// <summary>
/// Языки, слова которых можно учить (язык карточек).
/// Для каждого встроен CEFR-список слов по уровням и словарь перевода на русский.
/// Ответ на карточке всегда вводится по-русски.
/// </summary>
public static class LearningLanguages
{
    public static readonly (string Code, string Name)[] Supported =
    [
        ("en", "Английский"),
        ("de", "Немецкий"),
        ("es", "Испанский"),
        ("fr", "Французский"),
        ("it", "Итальянский"),
        ("pt", "Португальский"),
        ("tr", "Турецкий")
    ];

    public static string[] Codes => Supported.Select(s => s.Code).ToArray();

    public static string[] Names => Supported.Select(s => s.Name).ToArray();

    public static string NameOf(string code) =>
        Supported.FirstOrDefault(s => s.Code == code).Name ?? code;

    public static bool IsValid(string? code) =>
        code is not null && Codes.Contains(code.ToLowerInvariant());
}
