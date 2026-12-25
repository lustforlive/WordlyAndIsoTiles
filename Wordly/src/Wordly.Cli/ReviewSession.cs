using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Wordly.Core.SpacedRepetition;

namespace Wordly.Cli;

/// <summary>
/// Интерактивная сессия флешкарт в терминале.
/// Горячие клавиши:
///   Enter / Space — перевернуть карточку
///   1 — «знаю», 2 — «не знаю»
///   F1 или ? — справка по управлению
///   Q — выйти из сессии
/// </summary>
public static class ReviewSession
{
    private const string HelpText =
        """
        ── Управление в режиме повторения ──────────────────
          Enter / Space  перевернуть карточку (показать ответ)
          1              «знаю»      → слово поднимется на коробку выше
          2              «не знаю»   → слово вернётся в первую коробку
          F1 или ?       показать эту справку
          Q              выйти из сессии
        ────────────────────────────────────────────────────
        """;

    public static async Task<int> RunAsync(
        IWordRepository db, IReadOnlyList<WordEntry> queue, bool wordToFront, bool typeAnswerMode)
    {
        return typeAnswerMode
            ? await RunTypingSessionAsync(db, queue)
            : await RunFlipSessionAsync(db, queue, wordToFront);
    }

    /// <summary>
    /// Режим ввода перевода: показывается английское слово, пользователь
    /// печатает перевод, приложение проверяет (TranslationChecker)
    /// и двигает слово по коробкам Лейтнера. Новые слова (Id = 0) сохраняются в базу.
    /// </summary>
    private static async Task<int> RunTypingSessionAsync(IWordRepository db, IReadOnlyList<WordEntry> queue)
    {
        Console.WriteLine($"Сессия (ввод перевода): {queue.Count} карточек. F1 — справка, Q — выход.");
        var correct = 0;

        for (var i = 0; i < queue.Count; i++)
        {
            var entry = queue[i];
            var noTranslation = string.IsNullOrWhiteSpace(entry.Translation);

            Console.WriteLine();
            Console.WriteLine($"[{i + 1}/{queue.Count}] {entry.Word}  {entry.Phonetic}".TrimEnd() +
                              $"  (коробка {entry.LeitnerBox}/5)".Replace("(коробка 0/5)", "(новое слово)"));

            if (noTranslation)
                Console.WriteLine("  У этого слова ещё нет перевода — введите свой, он сохранится как эталон:");
            else
                Console.Write("  Перевод: ");

            Console.ForegroundColor = ConsoleColor.Cyan;
            var input = Console.ReadLine()?.Trim() ?? string.Empty;
            Console.ResetColor();

            if (input.Length > 0 && input.Equals("q", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine($"Сессия прервана. Верных ответов: {correct}/{i}");
                return 0;
            }

            string verdict;
            if (noTranslation)
            {
                if (input.Length == 0)
                {
                    Console.WriteLine($"  Перевод слова «{entry.Word}»: {entry.Definition[..Math.Min(80, entry.Definition.Length)]}…");
                    Console.WriteLine("  (пропущено — повторим позже)");
                    continue;
                }

                entry.Translation = input.ToLowerInvariant();
                await ApplyAnswerAsync(db, entry, isCorrect: true);
                correct++;
                Console.WriteLine($"  ✓ Перевод «{entry.Translation}» сохранён как эталон.");
            }
            else
            {
                var result = TranslationChecker.Check(input, entry.Translation);
                await ApplyAnswerAsync(db, entry, result.IsCorrect);

                if (result.Verdict == TranslationVerdict.Correct)
                {
                    correct++;
                    Console.WriteLine("  ✓ Верно!");
                }
                else if (result.Verdict == TranslationVerdict.Typo)
                    Console.WriteLine($"  ~ Опечатка, но засчитано. Правильно: {entry.Translation}");
                else
                    Console.WriteLine($"  ✗ Неверно. Правильный ответ: {entry.Translation}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Сессия завершена! Верных ответов: {correct}/{queue.Count}");
        return 0;
    }

    /// <summary>Флип-режим самопроверки («знаю» / «не знаю»).</summary>
    private static async Task<int> RunFlipSessionAsync(
        IWordRepository db, IReadOnlyList<WordEntry> queue, bool wordToFront)
    {
        Console.WriteLine($"Сессия: {queue.Count} карточек. Нажмите F1 для справки.");
        var correct = 0;

        for (var i = 0; i < queue.Count; i++)
        {
            var entry = queue[i];
            var revealed = false;

            while (true)
            {
                Console.WriteLine();
                Console.WriteLine($"[{i + 1}/{queue.Count}] Коробка {entry.LeitnerBox}/5");
                Console.WriteLine(new string('─', 44));

                if (!revealed)
                {
                    Console.WriteLine(wordToFront
                        ? $"  {entry.Word}"
                        : "  Что это за слово?");
                    if (!wordToFront)
                    {
                        Console.WriteLine();
                        PrintWrapped(entry.Definition, indent: "  ");
                    }
                    Console.WriteLine();
                    Console.WriteLine("  Enter/Space — перевернуть · F1 — справка · Q — выход");
                }
                else
                {
                    if (wordToFront)
                    {
                        Console.WriteLine($"  {entry.Definition}");
                        if (!string.IsNullOrWhiteSpace(entry.Example))
                        {
                            Console.WriteLine();
                            PrintWrapped($"Например: {entry.Example}", indent: "  ");
                        }
                    }
                    else
                    {
                        Console.WriteLine($"  {entry.Word}  {entry.Phonetic}");
                        if (!string.IsNullOrWhiteSpace(entry.PartOfSpeech))
                            Console.WriteLine($"  ({entry.PartOfSpeech})");
                    }
                    Console.WriteLine();
                    Console.WriteLine("  [1] Знаю   [2] Не знаю   [Q] Выход");
                }

                var key = Console.ReadKey(intercept: true);

                if (!revealed)
                {
                    switch (key.Key)
                    {
                        case ConsoleKey.Enter:
                        case ConsoleKey.Spacebar:
                            revealed = true;
                            continue;
                        case ConsoleKey.F1:
                            Console.WriteLine(HelpText);
                            continue;
                        case ConsoleKey.Q:
                            Console.WriteLine();
                            Console.WriteLine($"Сессия прервана. Верных ответов: {correct}/{i}");
                            return 0;
                        default:
                            if (key.KeyChar == '?')
                            {
                                Console.WriteLine(HelpText);
                                continue;
                            }
                            continue;
                    }
                }

                switch (key.Key)
                {
                    case ConsoleKey.D1 or ConsoleKey.NumPad1:
                        await ApplyAnswerAsync(db, entry, isCorrect: true);
                        correct++;
                        Console.WriteLine("  ✓ Верно — слово поднимается на коробку выше.");
                        break;

                    case ConsoleKey.D2 or ConsoleKey.NumPad2:
                        await ApplyAnswerAsync(db, entry, isCorrect: false);
                        Console.WriteLine("  ✗ Возвращаем в первую коробку — повторим раньше.");
                        break;

                    case ConsoleKey.F1:
                        Console.WriteLine(HelpText);
                        i--; // не считаем эту карточку показанной — покажем её снова
                        continue;

                    case ConsoleKey.Q:
                        Console.WriteLine();
                        Console.WriteLine($"Сессия прервана. Верных ответов: {correct}/{i}");
                        return 0;

                    default:
                        if (key.KeyChar == '?')
                        {
                            Console.WriteLine(HelpText);
                            i--; // не считаем эту карточку показанной — покажем её снова
                            continue;
                        }
                        continue;
                }

                break; // следующий вопрос
            }
        }

        Console.WriteLine();
        Console.WriteLine($"Сессия завершена! Верных ответов: {correct}/{queue.Count}");
        return 0;
    }

    /// <summary>
    /// Применить ответ: новое слово (Id = 0) при первом ответе сохраняется в базу,
    /// затем результат двигает слово по коробкам Лейтнера.
    /// </summary>
    private static async Task ApplyAnswerAsync(IWordRepository db, WordEntry card, bool isCorrect)
    {
        if (card.Id == 0)
        {
            await db.SaveWordAsync(card);
            Console.WriteLine($"  (новое слово «{card.Word}» добавлено в словарик)");
        }

        await db.UpdateReviewAsync(card, isCorrect);
    }

    private static void PrintWrapped(string text, string indent)
    {
        const int width = 60;
        foreach (var chunk in SplitLines(text, width))
            Console.WriteLine(indent + chunk);
    }

    private static IEnumerable<string> SplitLines(string text, int width)
    {
        var words = text.Split(' ');
        var line = string.Empty;

        foreach (var w in words)
        {
            if (line.Length + w.Length + 1 > width && line.Length > 0)
            {
                yield return line;
                line = w;
            }
            else
            {
                line = line.Length == 0 ? w : line + " " + w;
            }
        }

        if (line.Length > 0) yield return line;
    }
}
