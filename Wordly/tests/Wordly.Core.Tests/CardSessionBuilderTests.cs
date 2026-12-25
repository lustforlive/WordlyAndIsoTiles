using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты сборщика сессии карточек: приоритет повторений, добор новыми
/// словами из API, поведение при недоступном API.
/// </summary>
public class CardSessionBuilderTests
{
    [Fact]
    public async Task EmptyDictionary_FillsSessionWithNewApiWords()
    {
        var db = new FakeRepository();
        var builder = CreateBuilder(db, apiReturnsWords: true);

        var session = await builder.BuildSessionAsync(3);

        Assert.Equal(3, session.Count);
        Assert.All(session, w =>
        {
            Assert.Equal(0, w.Id);            // новые карточки ещё не в базе
            Assert.Equal("перевод", w.Translation);
        });
        Assert.Equal(3, session.Select(w => w.Word).Distinct().Count()); // слова не повторяются
    }

    [Fact]
    public async Task DueWordsComeFirst_ThenRecent_ThenNewWordsFromApi()
    {
        var db = new FakeRepository();
        await db.SaveWordAsync(new WordEntry { Word = "due", Definition = "x", NextReviewAt = DateTime.UtcNow.AddHours(-1) });
        await db.SaveWordAsync(new WordEntry { Word = "future", Definition = "x", NextReviewAt = DateTime.UtcNow.AddDays(2) });

        var builder = CreateBuilder(db, apiReturnsWords: true);
        var session = await builder.BuildSessionAsync(3);

        Assert.Equal(3, session.Count);
        Assert.Equal("due", session[0].Word);    // должное к повторению — первым
        Assert.Equal("future", session[1].Word); // затем недавние сохранённые
        Assert.Equal(0, session[2].Id);          // последняя — новая карточка из API
    }

    [Fact]
    public async Task ApiUnavailable_ReturnsOnlySavedWords()
    {
        var db = new FakeRepository();
        await db.SaveWordAsync(new WordEntry { Word = "saved", Definition = "x" });

        var builder = CreateBuilder(db, apiReturnsWords: false);
        var session = await builder.BuildSessionAsync(5);

        var entry = Assert.Single(session);
        Assert.Equal("saved", entry.Word);
    }

    [Fact]
    public async Task FullyLearnedList_ReturnsNothingNew()
    {
        var db = new FakeRepository();
        var builder = CreateBuilder(db, apiReturnsWords: true);

        // «выучен» весь встроенный список: рандомизатор не может предложить слово
        var exhausted = new ExhaustedRandomSource();
        var session = await new CardSessionBuilder(db, new FakeApi(true), new FakeTranslator(), exhausted)
            .BuildSessionAsync(3);

        Assert.Empty(session);
    }

    private static CardSessionBuilder CreateBuilder(FakeRepository db, bool apiReturnsWords) =>
        new(db, new FakeApi(apiReturnsWords), new FakeTranslator(), new RandomWordSource(new Random(7)));

    // ----- заглушки -----

    private class FakeApi(bool returns) : IDictionaryApiService
    {
        public Task<WordEntry?> LookupWordAsync(string word) =>
            Task.FromResult(returns
                ? new WordEntry { Word = word, Definition = $"definition of {word}" }
                : null);
    }

    private class FakeTranslator : ITranslationApiService
    {
        public Task<string?> TranslateAsync(string englishWord, string targetLanguage) =>
            Task.FromResult<string?>("перевод");
    }

    /// <summary>Рандомизатор, у которого «список слов исчерпан».</summary>
    private class ExhaustedRandomSource : RandomWordSource
    {
        public override RandomWordCandidate? GetRandomWord(
            IEnumerable<string> knownWords, string? level = null, string learningLanguage = "en") => null;
    }

    /// <summary>In-memory реализация IWordRepository.</summary>
    private class FakeRepository : IWordRepository
    {
        public event EventHandler<WordEntry>? WordAdded { add { } remove { } }
        public event EventHandler<WordReviewEventArgs>? WordReviewed { add { } remove { } }

        private readonly Dictionary<string, WordEntry> _words = new(StringComparer.OrdinalIgnoreCase);

        public Task<int> SaveWordAsync(WordEntry word)
        {
            if (word.Id == 0) word.Id = _words.Count + 1;
            _words[word.Word] = word;
            return Task.FromResult(1);
        }

        public Task<List<WordEntry>> GetAllWordsAsync() => Task.FromResult(_words.Values.ToList());

        public Task<WordEntry?> GetWordAsync(string word) =>
            Task.FromResult(_words.GetValueOrDefault(word.ToLowerInvariant().Trim()));

        public Task<int> DeleteWordAsync(WordEntry word) =>
            Task.FromResult(_words.Remove(word.Word) ? 1 : 0);

        public Task<List<WordEntry>> GetDueWordsAsync() =>
            Task.FromResult(_words.Values.Where(w => w.NextReviewAt <= DateTime.UtcNow).ToList());

        public Task UpdateReviewAsync(WordEntry word, bool isCorrect) => Task.CompletedTask;

        public Task<int> GetTotalWordsAsync() => Task.FromResult(_words.Count);
        public Task<int> GetLearnedWordsAsync() => Task.FromResult(0);
        public Task<int> GetDueCountAsync() => Task.FromResult(0);
        public Task<int> GetStreakDaysAsync() => Task.FromResult(0);
    }
}
