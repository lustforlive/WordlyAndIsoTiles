using Wordly.Core.Data;
using Wordly.Core.Models;

namespace Wordly.Core.Services;

/// <summary>
/// Собирает очередь карточек на сессию. Приоритет:
/// 1) слова, пора повторять (NextReviewAt ≤ сейчас);
/// 2) сохранённые недавно;
/// 3) если карточек меньше лимита — НОВЫЕ слова из открытого API:
///    случайное частотное слово уровня wordLevel → Free Dictionary API → перевод.
/// Новые карточки приходят с Id = 0 — сохраняются в базу после первого ответа.
/// В конце заполняются переводы карточек сессии (например, после смены языка).
/// </summary>
public class CardSessionBuilder(
    IWordRepository db,
    IDictionaryApiService dictionaryApi,
    ITranslationApiService translationApi,
    RandomWordSource randomSource)
{
    /// <summary>Максимум обращений к API на одну недостающую карточку (защита от недоступной сети).</summary>
    public const int MaxLookupAttemptsPerSession = 10;

    public async Task<List<WordEntry>> BuildSessionAsync(
        int maxCards, string? wordLevel = null, string learningLanguage = "en")
    {
        maxCards = Math.Clamp(maxCards, 1, 100);
        var session = new List<WordEntry>();

        // 1. Слова изучаемого языка, пора повторять
        session.AddRange((await db.GetDueWordsAsync())
            .Where(w => w.Language == learningLanguage)
            .Take(maxCards));

        // 2. Недобрали — недавние сохранённые слова того же языка
        if (session.Count < maxCards)
        {
            var taken = session.Select(w => w.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var word in (await db.GetAllWordsAsync())
                         .Where(w => w.Language == learningLanguage))
            {
                if (session.Count >= maxCards) break;
                if (!taken.Add(word.Word)) continue;
                session.Add(word);
            }
        }

        // 3. Добираем новыми словами из открытого API
        var known = (await db.GetAllWordsAsync())
            .Select(w => w.Word)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var attempts = 0;
        var consecutiveFailures = 0;
        while (session.Count < maxCards && attempts < MaxLookupAttemptsPerSession)
        {
            attempts++;

            var candidate = randomSource.GetRandomWord(known, wordLevel, learningLanguage);
            if (candidate == null) break; // встроенный список исчерпан

            known.Add(candidate.Word);

            var translation = await translationApi.TranslateAsync(candidate.Word, learningLanguage);
            var entry = new WordEntry
            {
                Word = candidate.Word,
                Language = learningLanguage,
                Phonetic = candidate.Phonetic,
                Definition = candidate.Definition,
                Translation = translation ?? string.Empty
            };

            // для английского дополняем карточку из Free Dictionary API
            if (learningLanguage == "en")
            {
                var apiEntry = await dictionaryApi.LookupWordAsync(candidate.Word);
                if (apiEntry == null)
                {
                    // два подряд неудачных запроса (404 или недоступная сеть) — прекращаем добор
                    consecutiveFailures++;
                    if (consecutiveFailures >= 2) break;
                    continue;
                }
                consecutiveFailures = 0;

                apiEntry.Language = learningLanguage;
                if (string.IsNullOrWhiteSpace(apiEntry.Translation))
                    apiEntry.Translation = entry.Translation;
                entry = apiEntry;
            }

            session.Add(entry); // Id == 0 — новая карточка из API
        }

        // Заполняем переводы карточек сессии, где их нет (например, после смены языка)
        foreach (var word in session.Where(w => string.IsNullOrWhiteSpace(w.Translation)))
        {
            var translation = await translationApi.TranslateAsync(word.Word, learningLanguage);
            word.Translation = translation ?? string.Empty;
        }

        return session;
    }
}
