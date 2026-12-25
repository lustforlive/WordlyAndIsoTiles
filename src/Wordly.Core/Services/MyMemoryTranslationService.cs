using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wordly.Core.Services;

/// <summary>DTO ответа MyMemory: { responseData: { translatedText }, responseStatus, matches }.</summary>
public class MyMemoryResponse
{
    [JsonPropertyName("responseData")]
    public MyMemoryResponseData? ResponseData { get; set; }

    [JsonPropertyName("responseStatus")]
    public int ResponseStatus { get; set; }

    /// <summary>Альтернативные варианты из памяти переводов.</summary>
    [JsonPropertyName("matches")]
    public List<MyMemoryMatch>? Matches { get; set; }
}

public class MyMemoryResponseData
{
    [JsonPropertyName("translatedText")]
    public string TranslatedText { get; set; } = string.Empty;
}

public class MyMemoryMatch
{
    [JsonPropertyName("translation")]
    public string Translation { get; set; } = string.Empty;
}

/// <summary>
/// Клиент бесплатного API перевода MyMemory (без ключа):
/// https://api.mymemory.translated.net/get?q=hello&amp;langpair={изучаемый}|ru
/// Резервный источник перевода после встроенного офлайн-словаря.
/// Ошибки и недоступность сети не бросают исключений — вернётся null.
/// </summary>
public class MyMemoryTranslationService : ITranslationApiService
{
    private readonly HttpClient _http;
    private const string BaseUrl = "https://api.mymemory.translated.net/get";

    public MyMemoryTranslationService(HttpClient http) => _http = http;

    /// <summary>Перевод слова на русский или null, если перевести не удалось.</summary>
    public async Task<string?> TranslateAsync(string englishWord, string sourceLanguage)
    {
        var term = englishWord.Trim();
        if (term.Length == 0) return null;

        try
        {
            var source = sourceLanguage.ToLowerInvariant();
            var url = $"{BaseUrl}?q={Uri.EscapeDataString(term)}&langpair={Uri.EscapeDataString(source)}%7Cru";
            var response = await _http.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize<MyMemoryResponse>(json);
            if (dto?.ResponseStatus != 200) return null;

            // Собираем кандидатов: главный ответ + альтернативы из памяти переводов.
            // MyMemory — «память переводов»: главный сегмент бывает транслитом
            // («CHUVSTVO GOLODA»), обрывком или на чужом языке, а правильный
            // перевод кириллицей часто лежит в совпадениях ниже.
            var candidates = new List<string>();
            var main = dto.ResponseData?.TranslatedText?.Trim();
            if (!string.IsNullOrWhiteSpace(main))
                candidates.Add(main);

            if (dto.Matches != null)
                candidates.AddRange(dto.Matches
                    .Select(m => m.Translation?.Trim() ?? string.Empty)
                    .Where(t => t.Length > 0));

            // первый кандидат с кириллицей (транслит и чужие языки отбрасываем)
            foreach (var candidate in candidates)
            {
                if (candidate.Length <= TranslationText.MaxLength &&
                    !candidate.StartsWith("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase) &&
                    TranslationText.HasCyrillic(candidate))
                    return candidate.ToLowerInvariant();
            }

            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"MyMemoryTranslationService error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Обратный перевод: русское слово → слово на изучаемом языке или null.</summary>
    public async Task<string?> TranslateFromRussianAsync(string russianWord, string targetLanguage)
    {
        var term = russianWord.Trim();
        if (term.Length == 0) return null;

        try
        {
            var target = targetLanguage.ToLowerInvariant();
            var url = $"{BaseUrl}?q={Uri.EscapeDataString(term)}&langpair=ru%7C{Uri.EscapeDataString(target)}";
            var response = await _http.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var dto = JsonSerializer.Deserialize<MyMemoryResponse>(json);
            if (dto?.ResponseStatus != 200) return null;

            var candidates = new List<string>();
            var main = dto.ResponseData?.TranslatedText?.Trim();
            if (!string.IsNullOrWhiteSpace(main))
                candidates.Add(main);
            if (dto.Matches != null)
                candidates.AddRange(dto.Matches
                    .Select(m => m.Translation?.Trim() ?? string.Empty)
                    .Where(t => t.Length > 0));

            foreach (var candidate in candidates)
            {
                if (TranslationText.IsValidReverseForLanguage(candidate, target))
                    return candidate.ToLowerInvariant();
            }

            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"MyMemoryTranslationService reverse error: {ex.Message}");
            return null;
        }
    }
}
