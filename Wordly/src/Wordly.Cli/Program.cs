using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Wordly.Core.Storage;
using Wordly.Core.SpacedRepetition;
using Wordly.Cli;

namespace Wordly.Cli;

/// <summary>
/// Wordly — консольный клиент над библиотекой Wordly.Core.
/// Демонстрирует переиспользование библиотеки в Console-приложении
/// и работу через параметры командной строки.
/// Все сообщения — на русском языке. Коды возврата: 0 — успех, 1 — ошибка
/// использования, 2 — не найдено.
/// </summary>
public static class Program
{
    private const string HelpText =
        """
        Wordly — тренажёр английских слов (консольная версия, ядро Wordly.Core)

        ИСПОЛЬЗОВАНИЕ:
          wordly <команда> [аргументы] [опции]

        КОМАНДЫ:
          search <word>        найти слово через Free Dictionary API и сохранить
          random               случайное частотное слово, которого нет в словарике:
                               выбрать и сохранить через API
          list                 показать все слова (с --due — только те, что пора повторить)
          show <word>          полная карточка слова
          delete <word>        удалить слово из словарика
          review               сессия флешкарт с интервальным повторением (Лейтнер)
            --cards <n>        сколько карточек показать за сессию (по умолчанию — из настроек)
            --reverse          режим «определение → слово» (флип-режим)
            --type             проверка вводом: печатаете перевод, приложение проверяет
            --flip             карточки-самопроверка «знаю / не знаю» (переопределяет настройку typing)
          export <file.json>   сохранить словарик (состояние) в JSON-файл
          import <file.json>   загрузить слова из JSON, пропуская дубликаты
          stats                статистика изучения
          settings             показать текущие настройки
          settings set theme   тема: system | light | dark
          settings set cards   карточек за сессию: число 1..50
          settings set mode    лицевая сторона карточки: word | definition
          settings set typing  проверка переводом вводом: on | off
          settings set level   уровень новых слов: a1 | a2 | b1 | b2 | c1 | c2 | any
          settings set language язык карточек: en | de | es | fr | it | pt | tr
          help                 эта справка (то же, что --help или -h)
          version              версия (то же, что --version)

        ГЛОБАЛЬНЫЕ ОПЦИИ:
          --db <path>          путь к файлу базы SQLite
          --settings <path>    путь к JSON-файлу настроек

        ГОРЯЧИЕ КЛАВИШИ (в режиме review):
          флип-режим: Enter/Space — перевернуть, 1 — знал, 2 — не знал
          режим ввода: напечатайте перевод и нажмите Enter; Enter на вердикте — далее
          F1 или ? — справка, Q — выйти из сессии

        ПРИМЕРЫ:
          wordly search serendipity
          wordly random
          wordly list --due
          wordly review --cards 10
          wordly export backup.json
          wordly settings set theme dark
          wordly --db ./test.db3 search apple

        ФАЙЛЫ СОСТОЯНИЯ (по умолчанию):
          ~/.wordly/wordly.db3    — база SQLite со словами
          ~/.wordly/settings.json — настройки (тема, размер сессии, режим карточек)
        """;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            return await RunAsync(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> RunAsync(string[] args)
    {
        // Глобальные опции --db / --settings
        string? dbPath = null, settingsPath = null;
        var commandArgs = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--db" when i + 1 < args.Length:
                    dbPath = args[++i];
                    break;
                case "--settings" when i + 1 < args.Length:
                    settingsPath = args[++i];
                    break;
                default:
                    commandArgs.Add(args[i]);
                    break;
            }
        }

        if (commandArgs.Count == 0)
        {
            if (args.Contains("--version") || args.Contains("-v"))
            {
                Console.WriteLine("Wordly 1.0.0");
                return 0;
            }
            Console.WriteLine(HelpText);
            return args.Contains("--help") || args.Contains("-h") ? 0 : 1;
        }

        var command = commandArgs[0].ToLowerInvariant();
        var rest = commandArgs.Skip(1).ToArray();

        switch (command)
        {
            case "help" or "--help" or "-h":
                Console.WriteLine(HelpText);
                return 0;

            case "version" or "--version" or "-v":
                Console.WriteLine("Wordly 1.0.0");
                return 0;
        }

        var (db, settings, exporter) = AppFactory.Create(dbPath, settingsPath);

        return command switch
        {
            "search" => await SearchAsync(db, settings.Settings, rest),
            "random" => await RandomAsync(db, settings.Settings),
            "list" => await ListAsync(db, rest),
            "show" => await ShowAsync(db, rest),
            "delete" => await DeleteAsync(db, rest),
            "review" => await ReviewAsync(db, settings.Settings, rest),
            "export" => await ExportAsync(db, exporter, rest),
            "import" => await ImportAsync(db, exporter, rest),
            "stats" => await StatsAsync(db),
            "settings" => await SettingsCommandAsync(db, settings, rest),
            _ => UnknownCommand(command)
        };
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Неизвестная команда «{command}». Введите 'wordly help', чтобы увидеть список команд.");
        return 1;
    }

    // ===== search =====

    private static async Task<int> SearchAsync(IWordRepository db, AppSettings settings, string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: wordly search <слово>");
            return 1;
        }

        var term = string.Join(" ", args);
        var existing = await db.GetWordAsync(term);
        if (existing != null)
        {
            Console.WriteLine($"Слово «{existing.Word}» уже есть в словарике (коробка {existing.LeitnerBox}/5).");
            return 0;
        }

        Console.WriteLine($"Ищу «{term}»…");
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Wordly/1.0)");
        var api = new Wordly.Core.Services.DictionaryApiService(http);
        var entry = await api.LookupWordAsync(term);

        if (entry == null)
        {
            Console.WriteLine($"Слово «{term}» не найдено в словарном API. Проверьте написание и подключение к интернету.");
            return 2;
        }

        // дополняем синонимами из Datamuse, если их не было
        if (string.IsNullOrWhiteSpace(entry.Synonyms))
        {
            var datamuse = new Wordly.Core.Services.DatamuseApiService(http);
            var synonyms = await datamuse.GetSynonymsAsync(entry.Word);
            entry.Synonyms = string.Join(", ", synonyms);
        }

        // русский перевод — эталон для автопроверки во флешкартах
        var translator = new Wordly.Core.Services.FallbackTranslationService(
            new Wordly.Core.Services.EmbeddedDictionaryService(),
            new Wordly.Core.Services.MyMemoryTranslationService(http),
            new Wordly.Core.Services.GoogleTranslateService(http));
        var translation = await translator.TranslateAsync(entry.Word, settings.LearningLanguage);
        if (!string.IsNullOrWhiteSpace(translation))
        {
            entry.Translation = translation;
            Console.WriteLine($"Перевод: {translation}");
        }

        await db.SaveWordAsync(entry);
        Console.WriteLine($"Добавлено «{entry.Word}»: {entry.Definition}");
        if (!string.IsNullOrWhiteSpace(entry.Phonetic))
            Console.WriteLine($"    {entry.Phonetic}");
        return 0;
    }

    // ===== random =====

    /// <summary>Случайное частотное слово, которого нет в словарике, + поиск через API.</summary>
    private static async Task<int> RandomAsync(IWordRepository db, AppSettings settings)
    {
        var known = (await db.GetAllWordsAsync()).Select(w => w.Word);
        var candidate = new RandomWordSource().GetRandomWord(known, null, settings.LearningLanguage);
        if (candidate == null)
        {
            Console.WriteLine("Все слова встроенного списка частотных уже есть в словарике. Впечатляет!");
            return 0;
        }

        Console.WriteLine($"Случайное слово: «{candidate.Word}»");
        return await SearchAsync(db, settings, [candidate.Word]);
    }

    // ===== list =====

    private static async Task<int> ListAsync(IWordRepository db, string[] args)
    {
        var onlyDue = args.Contains("--due");
        var words = onlyDue ? await db.GetDueWordsAsync() : await db.GetAllWordsAsync();

        if (words.Count == 0)
        {
            Console.WriteLine(onlyDue
                ? "Сейчас ничего не пора повторять. 🎉"
                : "Словарик пуст. Добавьте слова: wordly search <слово>");
            return 0;
        }

        Console.WriteLine($"{(onlyDue ? "Пора повторить" : "Сохранённые слова")} : {words.Count}");
        foreach (var w in words)
        {
            var marker = LeitnerScheduler.IsLearned(w) ? "✓" : " ";
            Console.WriteLine($"  {marker} {w.Word,-20} коробка {w.LeitnerBox}/5   показов {w.TimesShown}");
        }
        return 0;
    }

    // ===== show =====

    private static async Task<int> ShowAsync(IWordRepository db, string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: wordly show <слово>");
            return 1;
        }

        var entry = await db.GetWordAsync(string.Join(" ", args));
        if (entry == null)
        {
            Console.WriteLine("Слово не найдено в словарике.");
            return 2;
        }

        Console.WriteLine($"{entry.Word}  {entry.Phonetic}  ({entry.PartOfSpeech})");
        Console.WriteLine($"  Определение : {entry.Definition}");
        if (!string.IsNullOrWhiteSpace(entry.Example))  Console.WriteLine($"  Пример      : {entry.Example}");
        if (!string.IsNullOrWhiteSpace(entry.Synonyms)) Console.WriteLine($"  Синонимы    : {entry.Synonyms}");
        if (!string.IsNullOrWhiteSpace(entry.AudioUrl)) Console.WriteLine($"  Аудио       : {entry.AudioUrl}");
        if (!string.IsNullOrWhiteSpace(entry.Note))     Console.WriteLine($"  Заметка     : {entry.Note}");
        Console.WriteLine($"  Коробка Лейтнера: {entry.LeitnerBox}/5, следующее повторение {entry.NextReviewAt:dd.MM.yyyy HH:mm} UTC");
        Console.WriteLine($"  Ответов     : {entry.TimesCorrect} из {entry.TimesShown} верно");
        return 0;
    }

    // ===== delete =====

    private static async Task<int> DeleteAsync(IWordRepository db, string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: wordly delete <слово>");
            return 1;
        }

        var entry = await db.GetWordAsync(string.Join(" ", args));
        if (entry == null)
        {
            Console.WriteLine("Слово не найдено в словарике.");
            return 2;
        }

        await db.DeleteWordAsync(entry);
        Console.WriteLine($"Удалено «{entry.Word}».");
        return 0;
    }

    // ===== review =====

    private static async Task<int> ReviewAsync(IWordRepository db, AppSettings settings, string[] args)
    {
        var cards = settings.CardsPerSession;
        var wordToFront = settings.WordToFront;
        bool? typeMode = null; // по умолчанию — из настроек

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--cards" && i + 1 < args.Length && int.TryParse(args[++i], out var n))
                cards = Math.Clamp(n, 1, 100);
            else if (args[i] == "--reverse")
                wordToFront = false;
            else if (args[i] == "--type")
                typeMode = true;
            else if (args[i] == "--flip")
                typeMode = false;
        }

        var effectiveTypeMode = typeMode ?? settings.TypeAnswerMode;

        // очередь карточек: повторения → недавние → новые слова из открытого API
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Wordly/1.0)");
        var builder = new CardSessionBuilder(
            db,
            new Wordly.Core.Services.DictionaryApiService(http),
            new Wordly.Core.Services.MyMemoryTranslationService(http),
            new RandomWordSource());

        var queue = await builder.BuildSessionAsync(cards, settings.WordLevel, settings.LearningLanguage);
        if (queue.Count == 0)
        {
            Console.WriteLine("Карточки не загрузились: словарик пуст и API недоступен. Проверьте интернет и повторите.");
            return 0;
        }

        var newCount = queue.Count(w => w.Id == 0);
        if (newCount > 0)
            Console.WriteLine($"Новых слов из открытого API: {newCount}");

        if (!Console.IsInputRedirected || effectiveTypeMode)
            return await ReviewSession.RunAsync(db, queue, wordToFront, effectiveTypeMode);

        Console.WriteLine("Интерактивный режим review требует интерактивного терминала.");
        return 1;
    }

    // ===== export / import =====

    private static async Task<int> ExportAsync(IWordRepository db, DictionaryExporter exporter, string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: wordly export <файл.json>");
            return 1;
        }

        var words = await db.GetAllWordsAsync();
        var count = await exporter.ExportAsync(words, args[0]);
        Console.WriteLine($"Сохранено слов: {count} → {Path.GetFullPath(args[0])}");
        return 0;
    }

    private static async Task<int> ImportAsync(IWordRepository db, DictionaryExporter exporter, string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Использование: wordly import <файл.json>");
            return 1;
        }

        var added = await exporter.ImportIntoAsync(db, args[0]);
        Console.WriteLine($"Импортировано новых слов: {added} (из {Path.GetFullPath(args[0])})");
        return 0;
    }

    // ===== stats =====

    private static async Task<int> StatsAsync(IWordRepository db)
    {
        var total = await db.GetTotalWordsAsync();
        var learned = await db.GetLearnedWordsAsync();
        var due = await db.GetDueCountAsync();
        var streak = await db.GetStreakDaysAsync();
        var all = await db.GetAllWordsAsync();
        var shown = all.Sum(w => w.TimesShown);
        var correct = all.Sum(w => w.TimesCorrect);

        Console.WriteLine("┌─ Статистика Wordly ──────────────────────");
        Console.WriteLine($"│ Всего слов          : {total}");
        Console.WriteLine($"│ Выучено (коробка 4+): {learned}");
        Console.WriteLine($"│ Пора повторить      : {due}");
        Console.WriteLine($"│ Серия дней подряд   : {streak}");
        Console.WriteLine($"│ Точность ответов    : {(shown > 0 ? 100.0 * correct / shown : 0):F0}% ({correct} из {shown})");
        Console.WriteLine("└──────────────────────────────────────────");
        return 0;
    }

    // ===== settings =====

    private static async Task<int> SettingsCommandAsync(IWordRepository db, Wordly.Core.Settings.ISettingsStore store, string[] args)
    {
        var s = store.Settings;

        if (args.Length == 0)
        {
            Console.WriteLine("Текущие настройки:");
            Console.WriteLine($"  theme = {s.Theme.ToString().ToLowerInvariant()}   (system | light | dark)");
            Console.WriteLine($"  cards = {s.CardsPerSession}                (карточек за сессию)");
            Console.WriteLine($"  mode  = {(s.WordToFront ? "word" : "definition")}          (лицевая сторона карточки)");
            Console.WriteLine($"  typing= {(s.TypeAnswerMode ? "on" : "off")}            (проверка переводом вводом)");
            Console.WriteLine($"  level = {s.WordLevel.ToLowerInvariant()}                 (уровень новых слов CEFR)");
            Console.WriteLine($"  lang  = {s.LearningLanguage}                (язык карточек)");
            Console.WriteLine();
            Console.WriteLine("Изменить значение: wordly settings set theme dark");
            return 0;
        }

        if (args.Length >= 3 && args[0] == "set")
        {
            var value = args[2].ToLowerInvariant();
            switch (args[1].ToLowerInvariant())
            {
                case "theme" when value is "system" or "light" or "dark":
                    s.Theme = value switch
                    {
                        "light" => AppTheme.Light,
                        "dark" => AppTheme.Dark,
                        _ => AppTheme.System
                    };
                    break;

                case "cards" when int.TryParse(value, out var cards):
                    s.CardsPerSession = Math.Clamp(cards, 1, 50);
                    break;

                case "mode" when value is "word" or "definition":
                    s.WordToFront = value == "word";
                    break;

                case "typing" when value is "on" or "off":
                    s.TypeAnswerMode = value == "on";
                    break;

                case "level" when RandomWordSource.IsValidLevel(value):
                    s.WordLevel = value == "any" ? "any" : value.ToUpperInvariant();
                    break;

                case "language" when LearningLanguages.IsValid(value):
                    s.LearningLanguage = value.ToLowerInvariant();
                    break;

                default:
                    Console.Error.WriteLine("Допустимые ключи: theme (system|light|dark), cards (1..50), mode (word|definition), typing (on|off), level (a1|a2|b1|b2|c1|c2|any), language (en|de|es|fr|it|pt|tr) — язык карточек");
                    return 1;
            }

            await store.SaveAsync();
            Console.WriteLine("Настройки сохранены.");
            return 0;
        }

        Console.Error.WriteLine("Использование: wordly settings set <theme|cards|mode> <значение>");
        return 1;
    }
}
