namespace Wordly.Core.Services;

/// <summary>
/// Источник перевода английского слова на выбранный язык.
/// Реализации: встроенный офлайн-словарь (MUSE), MyMemory, Google Translate.
/// Все они объединяются в FallbackTranslationService с валидацией результата.
/// </summary>
public interface ITranslationApiService
{
    /// <summary>Перевод слова на целевой язык (код: ru, de, es…) или null при ошибке.</summary>
    Task<string?> TranslateAsync(string word, string targetLanguage);
}
