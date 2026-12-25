using System.Text.Json.Serialization;
using Wordly.Core.Services;

namespace Wordly.Core.Models;

/// <summary>
/// Сохранённое пользователем английское слово с метаданными для интервального повторения.
/// Хранится в локальной SQLite базе.
/// </summary>
public class WordEntry
{
    [SQLite.PrimaryKey, SQLite.AutoIncrement]
    public int Id { get; set; }

    /// <summary>Само слово (в нижнем регистре).</summary>
    public string Word { get; set; } = string.Empty;

    /// <summary>Основное определение (берётся из Free Dictionary API).</summary>
    public string Definition { get; set; } = string.Empty;

    /// <summary>Часть речи: noun, verb, adjective и т.д.</summary>
    public string PartOfSpeech { get; set; } = string.Empty;

    /// <summary>Фонетическая транскрипция, например /həˈləʊ/.</summary>
    public string Phonetic { get; set; } = string.Empty;

    /// <summary>URL аудио произношения.</summary>
    public string AudioUrl { get; set; } = string.Empty;

    /// <summary>Пример использования (если есть в API).</summary>
    public string Example { get; set; } = string.Empty;

    /// <summary>Синонимы через запятую (из Datamuse).</summary>
    public string Synonyms { get; set; } = string.Empty;

    /// <summary>Перевод на русский — эталон для автопроверки; варианты через запятую.</summary>
    public string Translation { get; set; } = string.Empty;

    /// <summary>Язык карточки (код: en, de, es, fr, it, pt, tr). Ответ вводится по-русски.</summary>
    public string Language { get; set; } = "en";

    /// <summary>Название языка карточки для интерфейса (не хранится в БД и не попадает в JSON).</summary>
    [SQLite.Ignore]
    [JsonIgnore]
    public string LanguageName => LearningLanguages.NameOf(Language);

    /// <summary>Дата добавления в словарик (UTC).</summary>
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    // Поля для алгоритма интервального повторения (Leitner)
    /// <summary>Номер коробки Leitner (1..5).</summary>
    public int LeitnerBox { get; set; } = 1;

    /// <summary>Дата следующего повторения.</summary>
    public DateTime NextReviewAt { get; set; } = DateTime.UtcNow;

    /// <summary>Сколько раз показано во флешкартах.</summary>
    public int TimesShown { get; set; } = 0;

    /// <summary>Сколько раз ответил правильно.</summary>
    public int TimesCorrect { get; set; } = 0;

    /// <summary>Пользовательская заметка/перевод на родной язык.</summary>
    public string Note { get; set; } = string.Empty;
}
