using Wordly.Core.SpacedRepetition;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>Тесты автопроверки перевода: варианты, нормализация, опечатки.</summary>
public class TranslationCheckerTests
{
    [Theory]
    [InlineData("дом", "ДОМ")]
    [InlineData("дом", "  дом  ")]
    [InlineData("ёлка", "ЁЛКА")]          // ё = е, регистр не важен
    [InlineData("дом.", "дом!")]          // знаки препинания не важны
    [InlineData("здание", "дом, здание")] // любой из вариантов через запятую
    [InlineData("строение", "дом / строение")] // слеш — разделитель вариантов
    public void Check_ExactMatch_AfterNormalization_IsCorrect(string input, string translation)
    {
        var result = TranslationChecker.Check(input, translation);

        Assert.Equal(TranslationVerdict.Correct, result.Verdict);
        Assert.True(result.IsCorrect);
    }

    [Theory]
    [InlineData("превет", "привет")]      // одна замена
    [InlineData("пивет", "привет")]       // один пропуск
    [InlineData("приивет", "привет")]     // одна лишняя буква
    [InlineData("до м", "дом")]           // пробел вместо буквы — расстояние 1
    public void Check_SmallTypo_CountsAsCorrectWithTypo(string input, string translation)
    {
        var result = TranslationChecker.Check(input, translation);

        Assert.Equal(TranslationVerdict.Typo, result.Verdict);
        Assert.True(result.IsCorrect); // опечатка засчитывается
    }

    [Fact]
    public void Check_TooManyMistakes_IsWrong()
    {
        var result = TranslationChecker.Check("пщщвеи", "привет"); // расстояние > допуска

        Assert.Equal(TranslationVerdict.Wrong, result.Verdict);
        Assert.False(result.IsCorrect);
    }

    [Fact]
    public void Check_DifferentWord_IsWrongAndReturnsReference()
    {
        var result = TranslationChecker.Check("книга", "дом");

        Assert.Equal(TranslationVerdict.Wrong, result.Verdict);
        Assert.Equal("дом", result.MatchedAnswer);
    }

    [Fact]
    public void Check_EmptyInput_IsWrong()
    {
        Assert.Equal(TranslationVerdict.Wrong, TranslationChecker.Check("   ", "дом").Verdict);
        Assert.Equal(TranslationVerdict.Wrong, TranslationChecker.Check(null, "дом").Verdict);
    }

    [Fact]
    public void Check_EmptyTranslation_IsWrong()
    {
        Assert.Equal(TranslationVerdict.Wrong, TranslationChecker.Check("дом", "").Verdict);
    }

    [Theory]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("дом", "дом", 0)]
    [InlineData("кот", "код", 1)]
    [InlineData("", "abc", 3)]
    public void LevenshteinDistance_ComputesCorrectly(string a, string b, int expected)
    {
        Assert.Equal(expected, TranslationChecker.LevenshteinDistance(a, b));
    }
}
