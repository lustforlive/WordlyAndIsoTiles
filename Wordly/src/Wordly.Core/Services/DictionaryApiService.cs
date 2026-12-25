using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using Wordly.Core.Models;

namespace Wordly.Core.Services;

/// <summary>
/// Клиент Free Dictionary API (https://dictionaryapi.dev).
/// Без ключа, без регистрации. Возвращает определения, транскрипцию, аудио, примеры.
/// HttpClient передаётся снаружи, поэтому класс не привязан к конкретному хосту.
/// </summary>
public class DictionaryApiService : IDictionaryApiService
{
    private readonly HttpClient _http;
    private const string BaseUrl = "https://api.dictionaryapi.dev/api/v2/entries/en/";

    public DictionaryApiService(HttpClient http)
    {
        _http = http;
    }

    /// <summary>
    /// Ищет слово в словаре. Если найдено — возвращает готовый WordEntry
    /// с заполненными определением, транскрипцией и аудио.
    /// </summary>
    public async Task<WordEntry?> LookupWordAsync(string word)
    {
        var term = word.ToLowerInvariant().Trim();
        if (string.IsNullOrWhiteSpace(term)) return null;

        try
        {
            var response = await _http.GetAsync(BaseUrl + Uri.EscapeDataString(term)).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                // 404 — слово не найдено
                return null;
            }

            var json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var results = JsonSerializer.Deserialize<List<DictionaryApiResponse>>(json);
            if (results == null || results.Count == 0) return null;

            return MapToEntry(results[0], term);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"DictionaryApiService error: {ex.Message}");
            return null;
        }
    }

    /// <summary>Преобразует первый элемент ответа API в карточку слова.</summary>
    private static WordEntry MapToEntry(DictionaryApiResponse first, string term)
    {
        var firstMeaning = first.Meanings?.FirstOrDefault();
        var firstDefinition = firstMeaning?.Definitions?.FirstOrDefault();
        if (firstDefinition == null)
            throw new InvalidOperationException($"No definitions found for '{term}'.");

        // Выбираем транскрипцию и аудио из списка phonetics
        var phoneticText = first.Phonetic;
        var audioUrl = string.Empty;
        if (first.Phonetics != null)
        {
            var withAudio = first.Phonetics.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Audio));
            audioUrl = withAudio?.Audio ?? string.Empty;
            // некоторые audio-URL без схемы, добавляем https:
            if (audioUrl.StartsWith("//")) audioUrl = "https:" + audioUrl;

            if (string.IsNullOrWhiteSpace(phoneticText))
            {
                phoneticText = first.Phonetics.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Text))?.Text;
            }
        }

        // Синонимы из определения (если есть)
        var synonyms = firstDefinition.Synonyms;
        if (synonyms.Count == 0 && firstMeaning?.Definitions != null)
        {
            // собираем синонимы со всех определений
            synonyms = firstMeaning.Definitions.SelectMany(d => d.Synonyms).Distinct().Take(5).ToList();
        }

        return new WordEntry
        {
            Word = term,
            Definition = firstDefinition.Definition,
            PartOfSpeech = firstMeaning?.PartOfSpeech ?? string.Empty,
            Phonetic = phoneticText ?? string.Empty,
            AudioUrl = audioUrl,
            Example = firstDefinition.Example ?? string.Empty,
            Synonyms = string.Join(", ", synonyms.Take(5))
        };
    }
}
