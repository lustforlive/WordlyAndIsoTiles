using Wordly.Core.Models;

namespace Wordly.Core.SpacedRepetition;

/// <summary>
/// Алгоритм интервального повторения Лейтнера (Leitner).
/// 5 коробок; правильный ответ переводит слово в следующую коробку,
/// неправильный возвращает в первую. Интервал между повторениями
/// растёт с номером коробки: 10 мин → 1 час → 1 день → 3 дня → 7 дней.
/// Класс не зависит ни от UI, ни от БД — только чистая логика,
/// поэтому легко тестируется и переиспользуется.
/// </summary>
public class LeitnerScheduler
{
    public const int MaxBox = 5;
    public const int MinBox = 1;

    private readonly TimeSpan[] _intervals;

    /// <summary>Создаёт планировщик с интервалами по умолчанию.</summary>
    public LeitnerScheduler()
        : this(
            TimeSpan.FromMinutes(10),
            TimeSpan.FromHours(1),
            TimeSpan.FromDays(1),
            TimeSpan.FromDays(3),
            TimeSpan.FromDays(7))
    {
    }

    /// <summary>Создаёт планировщик со своими интервалами (по одному на коробку).</summary>
    public LeitnerScheduler(params TimeSpan[] intervals)
    {
        if (intervals.Length != MaxBox)
            throw new ArgumentException($"Ожидается {MaxBox} интервала, получено {intervals.Length}.", nameof(intervals));

        _intervals = intervals;
    }

    /// <summary>Интервал до следующего повторения для данной коробки.</summary>
    public TimeSpan GetInterval(int box)
    {
        var index = Math.Clamp(box, MinBox, MaxBox) - MinBox;
        return _intervals[index];
    }

    /// <summary>
    /// Применяет результат ответа к слову: двигает коробку и пересчитывает
    /// дату следующего повторения. Возвращает true, если коробка повысилась.
    /// </summary>
    public bool ApplyReview(WordEntry word, bool isCorrect, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(word);

        word.TimesShown++;
        var movedUp = false;

        if (isCorrect)
        {
            word.TimesCorrect++;
            if (word.LeitnerBox < MaxBox)
            {
                word.LeitnerBox++;
                movedUp = true;
            }
        }
        else
        {
            word.LeitnerBox = MinBox;
        }

        word.NextReviewAt = nowUtc.Add(GetInterval(word.LeitnerBox));
        return movedUp;
    }

    /// <summary>Считается ли слово выученным (коробки 4 и 5).</summary>
    public static bool IsLearned(WordEntry word) =>
        word != null && word.LeitnerBox >= 4;
}
