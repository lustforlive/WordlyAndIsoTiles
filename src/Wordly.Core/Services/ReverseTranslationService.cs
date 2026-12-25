namespace Wordly.Core.Services;

/// <summary>
/// Обратный поиск для словаря: русское слово → слова на изучаемом языке.
/// Сначала встроенный офлайн-словарь (все найденные кандидаты), если там пусто —
/// сетевые MyMemory и Google (перевод ru → выбранный язык).
/// </summary>
public class ReverseTranslationService(
    EmbeddedDictionaryService embedded,
    MyMemoryTranslationService myMemory,
    GoogleTranslateService google)
{
    public async Task<IReadOnlyList<string>> FindWordsAsync(string russianWord, string targetLanguage)
    {
        if (string.IsNullOrWhiteSpace(russianWord)) return [];

        var fromDictionary = await embedded.FindSourceWordsAsync(russianWord, targetLanguage).ConfigureAwait(false);
        if (fromDictionary.Count > 0) return fromDictionary;

        try
        {
            var fromMyMemory = await myMemory.TranslateFromRussianAsync(russianWord, targetLanguage).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(fromMyMemory)) return [fromMyMemory];
        }
        catch
        {
            // сеть недоступна — пробуем следующий источник
        }

        try
        {
            var fromGoogle = await google.TranslateFromRussianAsync(russianWord, targetLanguage).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(fromGoogle)) return [fromGoogle];
        }
        catch
        {
            // сеть недоступна
        }

        return [];
    }
}
