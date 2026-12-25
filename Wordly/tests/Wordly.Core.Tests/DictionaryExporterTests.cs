using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Storage;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты сохранения состояния приложения: экспорт словарика в JSON,
/// загрузка обратно и слияние без дубликатов.
/// </summary>
public class DictionaryExporterTests : IDisposable
{
    private readonly DictionaryExporter _exporter = new();
    private readonly string _tempDir;

    public DictionaryExporterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "wordly-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* ignore */ }
    }

    private string TempFile(string name) => Path.Combine(_tempDir, name);

    private static List<WordEntry> SampleWords() =>
    [
        new WordEntry
        {
            Word = "serendipity",
            Definition = "The occurrence of events by chance in a happy way.",
            PartOfSpeech = "noun",
            Phonetic = "/ˌsɛrənˈdɪpɪti/",
            AudioUrl = "https://example.com/serendipity.mp3",
            Example = "A fortunate stroke of serendipity.",
            Synonyms = "chance, fluke",
            LeitnerBox = 3,
            TimesShown = 4,
            TimesCorrect = 3
        },
        new WordEntry
        {
            Word = "petrichor",
            Definition = "A pleasant smell from rain on dry earth.",
            PartOfSpeech = "noun",
            LeitnerBox = 1
        }
    ];

    [Fact]
    public async Task Export_CreatesFileWithAllWords()
    {
        var path = TempFile("export.json");

        var count = await _exporter.ExportAsync(SampleWords(), path);

        Assert.Equal(2, count);
        Assert.True(File.Exists(path));
        Assert.Contains("serendipity", await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Export_Import_RoundTrip_PreservesAllFields()
    {
        var path = TempFile("roundtrip.json");
        var original = SampleWords();
        await _exporter.ExportAsync(original, path);

        var imported = await _exporter.ImportAsync(path);

        Assert.Equal(2, imported.Count);
        var a = original[0];
        var b = imported.First(w => w.Word == a.Word);
        Assert.Equal(a.Definition, b.Definition);
        Assert.Equal(a.Phonetic, b.Phonetic);
        Assert.Equal(a.AudioUrl, b.AudioUrl);
        Assert.Equal(a.Example, b.Example);
        Assert.Equal(a.Synonyms, b.Synonyms);
        Assert.Equal(a.PartOfSpeech, b.PartOfSpeech);
        Assert.Equal(a.LeitnerBox, b.LeitnerBox);
        Assert.Equal(a.TimesShown, b.TimesShown);
        Assert.Equal(a.TimesCorrect, b.TimesCorrect);
        Assert.Equal(a.AddedAt, b.AddedAt);
        Assert.Equal(a.NextReviewAt, b.NextReviewAt);
    }

    [Fact]
    public async Task Import_MissingFile_Throws()
    {
        await Assert.ThrowsAsync<FileNotFoundException>(
            () => _exporter.ImportAsync(TempFile("nope.json")));
    }

    [Fact]
    public async Task ImportInto_SkipsDuplicates()
    {
        // Словарь, где слово уже есть
        var repository = new FakeRepository();
        await repository.SaveWordAsync(new WordEntry { Word = "serendipity", Definition = "old" });

        var path = TempFile("merge.json");
        await _exporter.ExportAsync(SampleWords(), path);

        var added = await _exporter.ImportIntoAsync(repository, path);

        Assert.Equal(1, added); // только petrichor
        var all = await repository.GetAllWordsAsync();
        Assert.Equal(2, all.Count);
        Assert.Equal("old", all.First(w => w.Word == "serendipity").Definition);
    }

    [Fact]
    public async Task ImportInto_ResetsIdsSoDatabaseAssignsNewOnes()
    {
        var repository = new FakeRepository();
        var path = TempFile("ids.json");
        await _exporter.ExportAsync(SampleWords(), path); // в файле сохранены старые Id

        await _exporter.ImportIntoAsync(repository, path);

        var all = await repository.GetAllWordsAsync();
        Assert.All(all, w => Assert.Equal(w.Id, _wordsOrder.IndexOf(w.Word) + 1)); // FakeRepository выдаёт Id 1..N
        Assert.Equal(2, all.Count);
    }

    private static readonly List<string> _wordsOrder = ["serendipity", "petrichor"];

    /// <summary>In-memory реализация IWordRepository для тестов.</summary>
    private sealed class FakeRepository : IWordRepository
    {
        public event EventHandler<WordEntry>? WordAdded { add { } remove { } }
        public event EventHandler<WordReviewEventArgs>? WordReviewed { add { } remove { } }

        private readonly Dictionary<string, WordEntry> _words = new();

        public Task<int> SaveWordAsync(WordEntry word)
        {
            word.Id = _words.Count + 1;
            _words[word.Word] = word;
            return Task.FromResult(1);
        }

        public Task<List<WordEntry>> GetAllWordsAsync()
            => Task.FromResult(_words.Values.ToList());

        public Task<WordEntry?> GetWordAsync(string word)
            => Task.FromResult(_words.GetValueOrDefault(word.ToLowerInvariant().Trim()));

        public Task<int> DeleteWordAsync(WordEntry word)
            => Task.FromResult(_words.Remove(word.Word) ? 1 : 0);

        public Task<List<WordEntry>> GetDueWordsAsync()
            => Task.FromResult(_words.Values.Where(w => w.NextReviewAt <= DateTime.UtcNow).ToList());

        public Task UpdateReviewAsync(WordEntry word, bool isCorrect)
            => Task.CompletedTask;

        public Task<int> GetTotalWordsAsync() => Task.FromResult(_words.Count);
        public Task<int> GetLearnedWordsAsync() => Task.FromResult(0);
        public Task<int> GetDueCountAsync() => Task.FromResult(0);
        public Task<int> GetStreakDaysAsync() => Task.FromResult(0);
    }
}
