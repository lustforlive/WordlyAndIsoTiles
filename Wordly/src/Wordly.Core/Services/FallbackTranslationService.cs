namespace Wordly.Core.Services;

/// <summary>
/// Композитный переводчик: пробует источники по очереди, пока не получит
/// русский перевод (ответ на карточке всегда по-русски — эталон обязан быть
/// кириллицей). Порядок: встроенный словарь → MyMemory → Google.
/// Если ни один источник не дал перевода — null, и пользователь вводит его
/// сам при первом показе карточки.
/// </summary>
public class FallbackTranslationService(params ITranslationApiService[] sources) : ITranslationApiService
{
    public async Task<string?> TranslateAsync(string englishWord, string sourceLanguage)
    {
        if (string.IsNullOrWhiteSpace(englishWord)) return null;

        foreach (var source in sources)
        {
            try
            {
                var translation = await source.TranslateAsync(englishWord, sourceLanguage).ConfigureAwait(false);
                if (TranslationText.HasCyrillic(translation))
                    return translation.ToLowerInvariant();
            }
            catch
            {
                // источник недоступен — пробуем следующий
            }
        }

        return null;
    }
}
