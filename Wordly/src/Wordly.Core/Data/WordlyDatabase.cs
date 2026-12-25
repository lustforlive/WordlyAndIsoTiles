using SQLite;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Wordly.Core.SpacedRepetition;

namespace Wordly.Core.Data;

/// <summary>
/// Локальная SQLite база приложения (реализация IWordRepository).
/// Хранит словарик пользователя и статистику изучения.
/// </summary>
public class WordlyDatabase : IWordRepository
{
    private readonly SQLiteAsyncConnection _connection;
    private readonly LeitnerScheduler _scheduler;

    /// <summary>Возникает при добавлении нового слова в словарик.</summary>
    public event EventHandler<WordEntry>? WordAdded;

    /// <summary>Возникает после успешного ответа в режиме флешкарт.</summary>
    public event EventHandler<WordReviewEventArgs>? WordReviewed;

    /// <param name="dbPath">Путь к файлу базы (каталог создаётся автоматически).</param>
    /// <param name="scheduler">Планировщик Лейтнера (по умолчанию — стандартные интервалы).</param>
    public WordlyDatabase(string dbPath, LeitnerScheduler? scheduler = null)
    {
        // гарантируем существование папки, чтобы --db с любым путём работал сразу
        var dir = Path.GetDirectoryName(Path.GetFullPath(dbPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        _connection = new SQLiteAsyncConnection(dbPath);
        _scheduler = scheduler ?? new LeitnerScheduler();
        _connection.CreateTableAsync<WordEntry>().Wait();
        MigrateLegacyDatabase();
        RepairNonCyrillicTranslations();
    }

    /// <summary>
    /// Ремонт старых записей: переводы-транслитерации или записи не на русском
    /// языке сбрасываются — при первом показе пользователь введёт перевод заново.
    /// Ответ на карточке всегда по-русски, поэтому эталон обязан быть кириллицей.
    /// </summary>
    private void RepairNonCyrillicTranslations()
    {
        try
        {
            var words = _connection.Table<WordEntry>().ToListAsync().GetAwaiter().GetResult();
            foreach (var word in words)
            {
                if (string.IsNullOrWhiteSpace(word.Translation)) continue;
                if (TranslationText.HasCyrillic(word.Translation)) continue;

                word.Translation = string.Empty;
                _connection.UpdateAsync(word).Wait();
            }
        }
        catch
        {
            // чистка не должна ломать запуск приложения
        }
    }

    /// <summary>
    /// Миграция баз, созданных до появления поля Translation: sqlite-net
    /// не добавляет колонки сам, поэтому выполняем ALTER TABLE вручную.
    /// Ошибка «column already exists» игнорируется.
    /// </summary>
    private void MigrateLegacyDatabase()
    {
        foreach (var column in new[] { "Translation", "Language" })
        {
            try
            {
                var definition = column == "Translation"
                    ? "TEXT NOT NULL DEFAULT ''"
                    : "TEXT NOT NULL DEFAULT 'en'";
                _connection.ExecuteAsync($"ALTER TABLE WordEntry ADD COLUMN {column} {definition}").Wait();
            }
            catch
            {
                // колонка уже есть — миграция не нужна
            }
        }
    }

    // ===== CRUD =====

    public async Task<int> SaveWordAsync(WordEntry word)
    {
        ArgumentNullException.ThrowIfNull(word);

        if (word.Id != 0)
        {
            return await _connection.UpdateAsync(word);
        }

        var rows = await _connection.InsertAsync(word);
        WordAdded?.Invoke(this, word);
        return rows;
    }

    public async Task<List<WordEntry>> GetAllWordsAsync()
    {
        return await _connection.Table<WordEntry>()
            .OrderByDescending(w => w.AddedAt)
            .ToListAsync();
    }

    public async Task<WordEntry?> GetWordAsync(string word)
    {
        var lower = word.ToLowerInvariant().Trim();
        return await _connection.Table<WordEntry>()
            .FirstOrDefaultAsync(w => w.Word == lower);
    }

    public async Task<int> DeleteWordAsync(WordEntry word)
    {
        return await _connection.DeleteAsync(word);
    }

    // ===== Leitner / интервальное повторение =====

    /// <summary>Слова, которые пора повторить сегодня.</summary>
    public async Task<List<WordEntry>> GetDueWordsAsync()
    {
        var now = DateTime.UtcNow;
        return await _connection.Table<WordEntry>()
            .Where(w => w.NextReviewAt <= now)
            .ToListAsync();
    }

    /// <summary>
    /// Обновить прогресс слова по ответу пользователя.
    /// Логика Leitner вынесена в Wordly.Core.SpacedRepetition.LeitnerScheduler.
    /// </summary>
    public async Task UpdateReviewAsync(WordEntry word, bool isCorrect)
    {
        ArgumentNullException.ThrowIfNull(word);

        _scheduler.ApplyReview(word, isCorrect, DateTime.UtcNow);
        await _connection.UpdateAsync(word);
        WordReviewed?.Invoke(this, new WordReviewEventArgs(word, isCorrect));
    }

    // ===== Статистика =====

    public async Task<int> GetTotalWordsAsync()
    {
        return await _connection.Table<WordEntry>().CountAsync();
    }

    public async Task<int> GetLearnedWordsAsync()
    {
        // Считаем "выученными" слова из коробок 4 и 5
        return await _connection.Table<WordEntry>()
            .Where(w => w.LeitnerBox >= 4)
            .CountAsync();
    }

    public async Task<int> GetDueCountAsync()
    {
        var now = DateTime.UtcNow;
        return await _connection.Table<WordEntry>()
            .Where(w => w.NextReviewAt <= now)
            .CountAsync();
    }

    /// <summary>Серия дней подряд, в которые пользователь добавлял хотя бы одно слово.</summary>
    public async Task<int> GetStreakDaysAsync()
    {
        var entries = await _connection.Table<WordEntry>().ToListAsync();
        var dates = entries
            .Select(w => w.AddedAt.Date)
            .Distinct()
            .ToList();

        if (dates.Count == 0) return 0;

        var today = DateTime.UtcNow.Date;
        var streak = 0;
        for (var d = today; ; d = d.AddDays(-1))
        {
            if (dates.Contains(d))
            {
                streak++;
            }
            else if (streak > 0)
            {
                break;
            }
            else if (d < today.AddDays(-1))
            {
                break;
            }
        }
        return streak;
    }
}
