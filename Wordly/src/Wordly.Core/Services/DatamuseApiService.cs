using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wordly.Core.Services;

/// <summary>
/// DTO ответа Datamuse API: https://api.datamuse.com/words?rel_syn=...
/// Каждый элемент — { "word": "...", "score": 123, "tags": [...] }
/// </summary>
public class DatamuseWord
{
    [JsonPropertyName("word")]
    public string Word { get; set; } = string.Empty;

    [JsonPropertyName("score")]
    public int Score { get; set; }

    [JsonPropertyName("tags")]
    public List<string>? Tags { get; set; }
}

/// <summary>
/// Клиент Datamuse API. Без ключа, до 100 000 запросов в день.
/// Используется для подбора синонимов (rel_syn), антонимов (rel_ant) и т.д.
/// </summary>
public class DatamuseApiService : IDatamuseApiService
{
    private readonly HttpClient _http;
    private const string BaseUrl = "https://api.datamuse.com/words";

    public DatamuseApiService(HttpClient http)
    {
        _http = http;
    }

    /// <summary>Возвращает список синонимов слова.</summary>
    public async Task<List<string>> GetSynonymsAsync(string word, int max = 8)
    {
        return await QueryAsync($"?rel_syn={Uri.EscapeDataString(word)}&max={max}");
    }

    /// <summary>Возвращает список антонимов слова.</summary>
    public async Task<List<string>> GetAntonymsAsync(string word, int max = 5)
    {
        return await QueryAsync($"?rel_ant={Uri.EscapeDataString(word)}&max={max}");
    }

    /// <summary>
    /// Возвращает «похожие по смыслу» слова — используется для мини-игры
    /// «выбери синоним», чтобы получить дополнительные дистракторы.
    /// </summary>
    public async Task<List<string>> GetRelatedWordsAsync(string word, int max = 10)
    {
        return await QueryAsync($"?ml={Uri.EscapeDataString(word)}&max={max}");
    }

    private async Task<List<string>> QueryAsync(string query)
    {
        try
        {
            var response = await _http.GetAsync(BaseUrl + query).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return new List<string>();

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var items = JsonSerializer.Deserialize<List<DatamuseWord>>(json);
            if (items == null) return new List<string>();

            return items
                .Where(i => !string.IsNullOrWhiteSpace(i.Word))
                .Select(i => i.Word)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"DatamuseApiService error: {ex.Message}");
            return new List<string>();
        }
    }
}
