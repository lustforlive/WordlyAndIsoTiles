using Wordly.Core.Models;
using Wordly.Core.SpacedRepetition;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты алгоритма интервального повторения Лейтнера:
/// правильный ответ повышает коробку (до 5), неправильный возвращает в первую,
/// интервал до следующего повторения растёт с номером коробки.
/// </summary>
public class LeitnerSchedulerTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);

    private static WordEntry NewEntry(int box = 1) => new()
    {
        Word = "test",
        LeitnerBox = box,
        NextReviewAt = Now
    };

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    [InlineData(4, 5)]
    public void CorrectAnswer_MovesWordToNextBox(int fromBox, int expectedBox)
    {
        var scheduler = new LeitnerScheduler();
        var word = NewEntry(fromBox);

        scheduler.ApplyReview(word, isCorrect: true, Now);

        Assert.Equal(expectedBox, word.LeitnerBox);
    }

    [Fact]
    public void CorrectAnswer_InTopBox_StaysInBox5()
    {
        var scheduler = new LeitnerScheduler();
        var word = NewEntry(LeitnerScheduler.MaxBox);

        scheduler.ApplyReview(word, isCorrect: true, Now);

        Assert.Equal(LeitnerScheduler.MaxBox, word.LeitnerBox);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void WrongAnswer_ReturnsWordToFirstBox(int fromBox)
    {
        var scheduler = new LeitnerScheduler();
        var word = NewEntry(fromBox);

        scheduler.ApplyReview(word, isCorrect: false, Now);

        Assert.Equal(LeitnerScheduler.MinBox, word.LeitnerBox);
    }

    [Theory]
    // После повышения коробки интервал берётся по НОВОЙ коробке
    // (1→2: час, 2→3: день, 3→4: 3 дня, 4→5: 7 дней, 5→5: 7 дней)
    [InlineData(1, 60)]
    [InlineData(2, 60 * 24)]
    [InlineData(3, 3 * 60 * 24)]
    [InlineData(4, 7 * 60 * 24)]
    [InlineData(5, 7 * 60 * 24)]
    public void NextReviewAt_UsesIntervalOfNewBox(int box, int expectedMinutes)
    {
        var scheduler = new LeitnerScheduler();
        var word = NewEntry(box);

        scheduler.ApplyReview(word, isCorrect: true, Now);

        Assert.Equal(Now.AddMinutes(expectedMinutes), word.NextReviewAt);
    }

    [Fact]
    public void ApplyReview_CountsTimesShownAndCorrect()
    {
        var scheduler = new LeitnerScheduler();
        var word = NewEntry();

        scheduler.ApplyReview(word, isCorrect: true, Now);
        scheduler.ApplyReview(word, isCorrect: true, Now);
        scheduler.ApplyReview(word, isCorrect: false, Now);

        Assert.Equal(3, word.TimesShown);
        Assert.Equal(2, word.TimesCorrect);
    }

    [Fact]
    public void IsLearned_TrueOnlyForBoxes4And5()
    {
        Assert.False(LeitnerScheduler.IsLearned(NewEntry(1)));
        Assert.False(LeitnerScheduler.IsLearned(NewEntry(3)));
        Assert.True(LeitnerScheduler.IsLearned(NewEntry(4)));
        Assert.True(LeitnerScheduler.IsLearned(NewEntry(5)));
    }

    [Fact]
    public void CustomIntervals_AreUsedForScheduling()
    {
        var scheduler = new LeitnerScheduler(
            TimeSpan.FromSeconds(30),
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(10),
            TimeSpan.FromMinutes(20));
        // старт из коробки 3, правильный ответ → коробка 4 → интервал 10 минут
        var word = NewEntry(3);

        scheduler.ApplyReview(word, isCorrect: true, Now);

        Assert.Equal(4, word.LeitnerBox);
        Assert.Equal(Now.AddMinutes(10), word.NextReviewAt);
    }

    [Fact]
    public void Constructor_RejectsWrongNumberOfIntervals()
    {
        Assert.Throws<ArgumentException>(() =>
            new LeitnerScheduler(TimeSpan.FromMinutes(1)));
    }
}
