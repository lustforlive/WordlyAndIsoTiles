using Wordly.Core.Models;

namespace Wordly.Core.Services;

/// <summary>
/// Клиент словарного API: ищет слово и возвращает готовую карточку.
/// Реализации: Free Dictionary API (DictionaryApiService).
/// Интерфейс позволяет подменить источник данных в тестах
/// или подключить другой словарный API без изменения остального кода.
/// </summary>
public interface IDictionaryApiService
{
    /// <summary>Ищет слово и возвращает заполненный WordEntry, либо null, если слово не найдено.</summary>
    Task<WordEntry?> LookupWordAsync(string word);
}

/// <summary>Клиент сервиса подбора слов (синонимы, антонимы, похожие по смыслу).</summary>
public interface IDatamuseApiService
{
    /// <summary>Возвращает список синонимов слова.</summary>
    Task<List<string>> GetSynonymsAsync(string word, int max = 8);

    /// <summary>Возвращает список антонимов слова.</summary>
    Task<List<string>> GetAntonymsAsync(string word, int max = 5);

    /// <summary>Возвращает «похожие по смыслу» слова.</summary>
    Task<List<string>> GetRelatedWordsAsync(string word, int max = 10);
}
