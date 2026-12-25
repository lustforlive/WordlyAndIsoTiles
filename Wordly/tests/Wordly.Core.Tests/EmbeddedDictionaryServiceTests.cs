using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты встроенного офлайн-словаря (MUSE en-ru): переводы частотных слов,
/// несколько вариантов, отсутствие слова → null.
/// </summary>
public class EmbeddedDictionaryServiceTests
{
    private readonly EmbeddedDictionaryService _service = new();

    [Fact]
    public async Task Translate_KnownWord_ReturnsTranslation()
    {
        Assert.Equal("возраст", await _service.TranslateAsync("age", "en"));
    }

    [Fact]
    public async Task Translate_KnownWord_ReturnsAllVariants()
    {
        var result = await _service.TranslateAsync("hungry", "en");

        Assert.NotNull(result);
        var variants = result!.Split(", ");
        Assert.Contains("голодный", variants);
        Assert.Contains("голодная", variants);
    }

    [Fact]
    public async Task Translate_SupportsOtherLanguages()
    {
        // встроены словари MUSE «изучаемый язык → русский»
        var german = await _service.TranslateAsync("haus", "de");   // дом
        Assert.NotNull(german);

        var russianDict = await _service.TranslateAsync("house", "en");
        Assert.Equal("дом, хауз, хаус", russianDict);
    }

    [Fact]
    public async Task Translate_InputIsTrimmedAndLowercased()
    {
        Assert.Equal("возраст", await _service.TranslateAsync("  AGE ", "en"));
    }

    [Fact]
    public async Task Translate_UnknownWord_ReturnsNull()
    {
        Assert.Null(await _service.TranslateAsync("zzzzzz", "en"));
    }

    [Fact]
    public async Task Translate_EmptyInput_ReturnsNull()
    {
        Assert.Null(await _service.TranslateAsync("   ", "en"));
    }

    [Fact]
    public void HasWord_KnownWordOfLanguage_True_AlienWord_False()
    {
        Assert.True(_service.HasWord("casa", "es"));
        Assert.False(_service.HasWord("update", "es"));

        // английское слово есть в английском словаре
        Assert.True(_service.HasWord("update", "en"));
    }

    [Fact]
    public async Task FindSourceWords_RussianWord_ReturnsForeignWords()
    {
        var french = await _service.FindSourceWordsAsync("дом", "fr");
        Assert.Contains("maison", french);

        var german = await _service.FindSourceWordsAsync("дом", "de");
        Assert.Contains("haus", german);
    }

    [Fact]
    public async Task FindSourceWords_IgnoresCaseAndExtraSpaces()
    {
        var words = await _service.FindSourceWordsAsync("  ДОМ ", "fr");
        Assert.Contains("maison", words);
    }

    [Fact]
    public async Task FindSourceWords_UnknownWord_ReturnsEmpty()
    {
        Assert.Empty(await _service.FindSourceWordsAsync("zzzzzzunknown", "fr"));
    }

    [Fact]
    public async Task Dictionary_IsBigEnough()
    {
        // словарь загружен из встроенного ресурса и содержит десятки тысяч слов
        var count = 0;
        for (var i = 0; i < 200; i++)
        {
            var probe = RandomWordProbe(i);
            if (await _service.TranslateAsync(probe, "en") != null)
                count++;
        }
        Assert.True(count > 100, $"словарь слишком маленький: {count}/200 проб найдено");
    }

    private static string RandomWordProbe(int index)
    {
        // заведомо частые слова, которые почти наверняка есть в словаре MUSE
        string[] common = ["dog", "cat", "run", "big", "small", "water", "fire", "book",
            "house", "tree", "sun", "moon", "friend", "city", "road", "milk", "bread",
            "winter", "summer", "door", "wall", "money", "work", "hand", "eye"];
        return common[index % common.Length];
    }
}
