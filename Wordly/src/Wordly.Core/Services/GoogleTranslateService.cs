using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace Wordly.Core.Services;

/// <summary>
/// Перевод через открытый (без ключа) эндпоинт Google Translate:
/// https://translate.googleapis.com/translate_a/single?client=gtx&amp;sl=de&amp;tl=ru&amp;dt=t&amp;q=haus
/// Резервный источник перевода (основной — встроенный словарь и MyMemory).
/// Ошибки и недоступность сети не бросают исключений — вернётся null.
/// </summary>
public class GoogleTranslateService : ITranslationApiService
{
    private readonly HttpClient _http;
    private const string BaseUrl =
        "https://translate.googleapis.com/translate_a/single?";

    public GoogleTranslateService(HttpClient http) => _http = http;

    public async Task<string?> TranslateAsync(string englishWord, string sourceLanguage)
    {
        var term = englishWord.Trim();
        if (term.Length == 0) return null;

        try
        {
            var url = $"{BaseUrl}client=gtx&sl={Uri.EscapeDataString(sourceLanguage.ToLowerInvariant())}&tl=ru&dt=t&q={Uri.EscapeDataString(term)}";
            var response = await _http.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);

            // структура: [[["привет","hello",null,null,10], ["(перевод)","...",...]], ...]
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array ||
                root.GetArrayLength() == 0 ||
                root[0].ValueKind != JsonValueKind.Array)
                return null;

            var result = string.Concat(root[0].EnumerateArray()
                .Where(s => s.GetArrayLength() > 0 && s[0].ValueKind == JsonValueKind.String)
                .Select(s => s[0].GetString()));

            return string.IsNullOrWhiteSpace(result) ? null : result.Trim().ToLowerInvariant();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"GoogleTranslateService error: {ex.Message}");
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
            var url = $"{BaseUrl}client=gtx&sl=ru&tl={Uri.EscapeDataString(target)}&dt=t&q={Uri.EscapeDataString(term)}";
            var response = await _http.GetAsync(url).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);

            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array ||
                root.GetArrayLength() == 0 ||
                root[0].ValueKind != JsonValueKind.Array)
                return null;

            var result = string.Concat(root[0].EnumerateArray()
                .Where(s => s.GetArrayLength() > 0 && s[0].ValueKind == JsonValueKind.String)
                .Select(s => s[0].GetString()))
                .Trim();

            if (!TranslationText.IsValidReverseForLanguage(result, target))
                return null;

            return result.ToLowerInvariant();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"GoogleTranslateService reverse error: {ex.Message}");
            return null;
        }
    }
}
