using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>Тесты проверки «годности» перевода (кириллица, транслит, мусор).</summary>
public class TranslationTextTests
{
    [Theory]
    [InlineData("дом")]
    [InlineData("дом, здание")]
    [InlineData("чувство голода")]
    [InlineData("Привет!")]
    public void IsUsable_CyrillicTranslation_IsUsable(string translation)
    {
        Assert.True(TranslationText.IsValidForLanguage(translation, "ru"));
    }

    [Theory]
    [InlineData("chuvstvo goloda")]          // латинская транслитерация — главный кейс
    [InlineData("golod")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("MYMEMORY WARNING: YOU USED ALL AVAILABLE FREE TRANSLATIONS FOR TODAY")]
    [InlineData("NO QUERY SPECIFIED")]
    public void IsUsable_TransliterationAndJunk_IsRejected(string? translation)
    {
        Assert.False(TranslationText.IsValidForLanguage(translation, "ru"));
    }

    [Fact]
    public void IsUsable_TooLong_IsRejected()
    {
        Assert.False(TranslationText.IsValidForLanguage(new string('а', 100), "ru"));
        Assert.True(TranslationText.IsValidForLanguage(new string('а', 40), "ru"));
    }

    [Theory]
    [InlineData("дом", true)]
    [InlineData("chuvstvo goloda", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void HasCyrillic_DetectsCyrillicOnly(string? text, bool expected)
    {
        Assert.Equal(expected, TranslationText.HasCyrillic(text));
    }
}
