using System.Text.Json.Serialization;

namespace Wordly.Core.Services;

/// <summary>
/// DTO под ответ Free Dictionary API: https://api.dictionaryapi.dev/api/v2/entries/en/{word}
/// </summary>
public class DictionaryApiResponse
{
    [JsonPropertyName("word")]
    public string Word { get; set; } = string.Empty;

    [JsonPropertyName("phonetic")]
    public string? Phonetic { get; set; }

    [JsonPropertyName("phonetics")]
    public List<Phonetic>? Phonetics { get; set; }

    [JsonPropertyName("meanings")]
    public List<Meaning>? Meanings { get; set; }

    [JsonPropertyName("origin")]
    public string? Origin { get; set; }
}

public class Phonetic
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("audio")]
    public string? Audio { get; set; }
}

public class Meaning
{
    [JsonPropertyName("partOfSpeech")]
    public string PartOfSpeech { get; set; } = string.Empty;

    [JsonPropertyName("definitions")]
    public List<DefinitionItem> Definitions { get; set; } = new();
}

public class DefinitionItem
{
    [JsonPropertyName("definition")]
    public string Definition { get; set; } = string.Empty;

    [JsonPropertyName("example")]
    public string? Example { get; set; }

    [JsonPropertyName("synonyms")]
    public List<string> Synonyms { get; set; } = new();

    [JsonPropertyName("antonyms")]
    public List<string> Antonyms { get; set; } = new();
}
