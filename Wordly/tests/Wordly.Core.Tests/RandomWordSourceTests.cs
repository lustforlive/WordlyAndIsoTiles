using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты встроенных списков частотных слов по языкам и уровням CEFR:
/// выбор случайного слова, которого нет в словарике, исчерпание списка,
/// фильтрация по уровню и по языку обучения.
/// </summary>
public class RandomWordSourceTests
{
    private const string Lang = "en";
    private readonly RandomWordSource _source = new(new Random(42));

    [Fact]
    public void GetRandomWord_ReturnsWordNotInKnownList()
    {
        var known = new[] { "abandon", "ability", "absorb" };

        var word = _source.GetRandomWord(known, null, Lang);

        Assert.NotNull(word);
        Assert.DoesNotContain(word.Word, known);
        Assert.Contains(word.Word, _source.Words(Lang));
    }

    [Fact]
    public void GetRandomWord_KnownComparisonIsCaseInsensitive()
    {
        // все слова списка «выучены» — но в другом регистре
        var known = _source.Words(Lang).Select(w => w.ToUpperInvariant());

        Assert.Null(_source.GetRandomWord(known, null, Lang));
    }

    [Fact]
    public void GetRandomWord_AllKnown_ReturnsNull()
    {
        Assert.Null(_source.GetRandomWord(_source.Words(Lang), null, Lang));
    }

    [Fact]
    public void Words_AreLowercaseAndUnique()
    {
        var words = _source.Words(Lang);

        Assert.NotEmpty(words);
        Assert.All(words, w => Assert.Equal(w, w.ToLowerInvariant()));
        Assert.Equal(words.Count, words.Distinct().Count());
    }

    [Fact]
    public void EnglishList_IsBigEnough()
    {
        Assert.True(_source.Words(Lang).Count > 5000,
            $"ожидалось > 5000 слов, получено {_source.Words(Lang).Count}");
    }

    [Fact]
    public void GetRandomWord_WithLevelA1_ReturnsOnlyA1Words()
    {
        for (var i = 0; i < 20; i++)
        {
            var word = _source.GetRandomWord([], "A1", Lang);

            Assert.NotNull(word);
            Assert.Equal("A1", word!.Level);
        }
    }

    [Fact]
    public void GetRandomWord_WithLevelIsCumulative_A2IncludesA1AndA2()
    {
        var allowed = new[] { "A1", "A2" };

        for (var i = 0; i < 30; i++)
        {
            var word = _source.GetRandomWord([], "A2", Lang);

            Assert.NotNull(word);
            Assert.Contains(word!.Level, allowed);
        }
    }

    [Fact]
    public void GetRandomWord_LevelAndKnownCombined_FiltersBoth()
    {
        var known = _source.GetRandomWord([], "A1", Lang)!.Word;

        for (var i = 0; i < 10; i++)
        {
            var word = _source.GetRandomWord([known], "A1", Lang);

            Assert.NotNull(word);
            Assert.NotEqual(known, word!.Word);
            Assert.Equal("A1", word.Level);
        }
    }

    [Fact]
    public void GetRandomWord_PerLanguage_ReturnsWordsOfThatLanguage()
    {
        // немецкий список: слова уровня A1 с IPA из встроенного ресурса
        var word = _source.GetRandomWord([], "A1", "de");

        Assert.NotNull(word);
        Assert.Equal("A1", word!.Level);
    }

    [Fact]
    public void FindWord_FindsKnownWordCaseInsensitive_WithMetadata()
    {
        var found = _source.FindWord("HINTEN", "de");

        Assert.NotNull(found);
        Assert.Equal("hinten", found!.Word);
        Assert.False(string.IsNullOrWhiteSpace(found.Phonetic));
        Assert.False(string.IsNullOrWhiteSpace(found.Definition));
    }

    [Fact]
    public void FindWord_UnknownWord_ReturnsNull()
    {
        Assert.Null(_source.FindWord("zzzzzzunknown", "fr"));
    }

    [Fact]
    public void IsValidLevel_AcceptsKnownLevelsAndAny()
    {
        Assert.True(RandomWordSource.IsValidLevel(null));
        Assert.True(RandomWordSource.IsValidLevel("any"));
        Assert.True(RandomWordSource.IsValidLevel("b2"));
        Assert.False(RandomWordSource.IsValidLevel("D9"));
    }
}
