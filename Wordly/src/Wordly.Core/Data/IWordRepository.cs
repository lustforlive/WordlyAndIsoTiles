using Wordly.Core.Models;

namespace Wordly.Core.Data;

/// <summary>
/// Хранилище словарика пользователя.
/// Интерфейс отделяет бизнес-логику от способа хранения: сейчас это SQLite,
/// но можно подменить на файл, REST API или in-memory реализацию в тестах.
/// </summary>
public interface IWordRepository
{
    /// <summary>Возникает при добавлении нового слова в словарик.</summary>
    event EventHandler<WordEntry>? WordAdded;

    /// <summary>Возникает после успешного ответа в режиме флешкарт.</summary>
    event EventHandler<WordReviewEventArgs>? WordReviewed;

    Task<int> SaveWordAsync(WordEntry word);

    Task<List<WordEntry>> GetAllWordsAsync();

    Task<WordEntry?> GetWordAsync(string word);

    Task<int> DeleteWordAsync(WordEntry word);

    /// <summary>Слова, которые пора повторить сегодня.</summary>
    Task<List<WordEntry>> GetDueWordsAsync();

    /// <summary>Обновить прогресс слова по ответу пользователя (алгоритм Leitner).</summary>
    Task UpdateReviewAsync(WordEntry word, bool isCorrect);

    Task<int> GetTotalWordsAsync();

    Task<int> GetLearnedWordsAsync();

    Task<int> GetDueCountAsync();

    /// <summary>Серия дней подряд, в которые пользователь добавлял хотя бы одно слово.</summary>
    Task<int> GetStreakDaysAsync();
}

/// <summary>Аргументы события WordReviewed.</summary>
public class WordReviewEventArgs : EventArgs
{
    public WordEntry Word { get; }
    public bool IsCorrect { get; }

    public WordReviewEventArgs(WordEntry word, bool isCorrect)
    {
        Word = word;
        IsCorrect = isCorrect;
    }
}
