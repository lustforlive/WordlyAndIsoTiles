using Wordly.Core.Data;
using Wordly.Core.Models;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Интеграционные тесты SQLite-репозитория WordlyDatabase:
/// события, защита от дубликатов, фильтр должных к повторению, серия дней.
/// </summary>
public class WordlyDatabaseTests : IDisposable
{
    private readonly WordlyDatabase _db;
    private readonly string _tempDir;

    public WordlyDatabaseTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "wordly-tests", Guid.NewGuid().ToString("N"));
        _db = new WordlyDatabase(Path.Combine(_tempDir, "test.db3"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* ignore */ }
    }

    [Fact]
    public async Task SaveWord_Insert_RaisesWordAddedEventOnce()
    {
        var added = new List<WordEntry>();
        _db.WordAdded += (_, w) => added.Add(w);

        var word = new WordEntry { Word = "hello", Definition = "A greeting." };
        await _db.SaveWordAsync(word);
        await _db.SaveWordAsync(word); // update — событие не должно сработать

        var entry = Assert.Single(added);
        Assert.Equal("hello", entry.Word);
        Assert.NotEqual(0, entry.Id); // SQLite выдала новый Id
    }

    [Fact]
    public async Task SaveWord_Insert_ThenUpdate_DoesNotDuplicate()
    {
        var word = new WordEntry { Word = "world", Definition = "The earth." };
        await _db.SaveWordAsync(word);

        word.Note = "привет";
        await _db.SaveWordAsync(word); // update по существующему Id

        var all = await _db.GetAllWordsAsync();
        var stored = Assert.Single(all);
        Assert.Equal("world", stored.Word);
        Assert.Equal("привет", stored.Note);
    }

    [Fact]
    public async Task GetWord_IsCaseInsensitiveAndTrimmed()
    {
        await _db.SaveWordAsync(new WordEntry { Word = "apple", Definition = "A fruit." });

        var found = await _db.GetWordAsync("  APPLE ");

        Assert.NotNull(found);
        Assert.Equal("apple", found!.Word);
        Assert.Null(await _db.GetWordAsync("banana"));
    }

    [Fact]
    public async Task GetDueWords_ReturnsOnlyWordsWithNextReviewAtPassed()
    {
        var now = DateTime.UtcNow;
        await _db.SaveWordAsync(new WordEntry { Word = "due", NextReviewAt = now.AddMinutes(-5) });
        await _db.SaveWordAsync(new WordEntry { Word = "future", NextReviewAt = now.AddDays(3) });

        var due = await _db.GetDueWordsAsync();

        var entry = Assert.Single(due);
        Assert.Equal("due", entry.Word);
        Assert.Equal(1, await _db.GetDueCountAsync());
    }

    [Fact]
    public async Task UpdateReview_MovesBoxAndRaisesWordReviewedEvent()
    {
        var reviewed = new List<WordReviewEventArgs>();
        _db.WordReviewed += (_, e) => reviewed.Add(e);

        var word = new WordEntry { Word = "review", Definition = "To look again." };
        await _db.SaveWordAsync(word);

        await _db.UpdateReviewAsync(word, isCorrect: true);

        var args = Assert.Single(reviewed);
        Assert.True(args.IsCorrect);
        Assert.Equal(2, word.LeitnerBox);
        Assert.Equal(1, word.TimesShown);
        Assert.Equal(1, word.TimesCorrect);
        Assert.Equal(0, await _db.GetLearnedWordsAsync()); // коробка 2 — ещё не выучено

        // доводим до коробки 4 — считаем выученным
        await _db.UpdateReviewAsync(word, isCorrect: true);
        await _db.UpdateReviewAsync(word, isCorrect: true);
        Assert.Equal(4, word.LeitnerBox);
        Assert.Equal(1, await _db.GetLearnedWordsAsync());
    }

    [Fact]
    public async Task GetStreakDays_CountsConsecutiveDaysIncludingToday()
    {
        var today = DateTime.UtcNow.Date;

        await _db.SaveWordAsync(new WordEntry { Word = "a", AddedAt = today });
        Assert.Equal(1, await _db.GetStreakDaysAsync());

        await _db.SaveWordAsync(new WordEntry { Word = "b", AddedAt = today.AddDays(-1) });
        Assert.Equal(2, await _db.GetStreakDaysAsync());

        // пропуск дня разрывает серию
        await _db.SaveWordAsync(new WordEntry { Word = "c", AddedAt = today.AddDays(-4) });
        Assert.Equal(2, await _db.GetStreakDaysAsync());
    }

    [Fact]
    public async Task DeleteWord_RemovesFromRepository()
    {
        var word = new WordEntry { Word = "temp", Definition = "Temporary." };
        await _db.SaveWordAsync(word);
        Assert.Equal(1, await _db.GetTotalWordsAsync());

        await _db.DeleteWordAsync(word);

        Assert.Equal(0, await _db.GetTotalWordsAsync());
        Assert.Null(await _db.GetWordAsync("temp"));
    }
}
