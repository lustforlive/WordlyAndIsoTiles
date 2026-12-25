using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Wordly.Core.Settings;
using Wordly.Core.Storage;
using Wordly.Gui.Services;

namespace Wordly.Gui.ViewModels;

/// <summary>
/// ViewModel раздела «Словарь»: поиск слова через API, список сохранённых слов,
/// детали карточки, удаление, экспорт/импорт JSON и история правок (Ctrl+Z / Ctrl+Y).
/// </summary>
public partial class DictionaryViewModel : ObservableObject
{
    private readonly IWordRepository _db;
    private readonly IDictionaryApiService _api;
    private readonly IDatamuseApiService _datamuse;
    private readonly ITranslationApiService _translator;
    private readonly EmbeddedDictionaryService _embedded;
    private readonly ReverseTranslationService _reverse;
    private readonly ISettingsStore _settings;
    private readonly DictionaryExporter _exporter;
    private readonly RandomWordSource _randomSource;
    private readonly AudioPlayerService _audio;
    private readonly DialogService _dialogs;

    /// <summary>История правок для «Отменить»: снимки всего словарика.</summary>
    private readonly Stack<List<WordEntry>> _undoStack = new();

    /// <summary>История правок для «Повторить».</summary>
    private readonly Stack<List<WordEntry>> _redoStack = new();

    /// <summary>Все слова из базы (до фильтра по языку).</summary>
    private List<WordEntry> _allWords = [];

    /// <summary>Вызывается, когда нужно поставить фокус в поле поиска.</summary>
    public event Action? SearchFocusRequested;

    public ObservableCollection<WordEntry> Words { get; } = [];

    /// <summary>Варианты фильтра списка: «Все языки» + поддерживаемые языки.</summary>
    public static string[] LanguageFilterOptions => ["Все языки", .. LearningLanguages.Names];

    /// <summary>Выбранный фильтр по языку (0 — все языки).</summary>
    [ObservableProperty]
    private int _languageFilterIndex;

    /// <summary>Фильтр по языку ничего не нашёл (в словарике слова есть, но других языков).</summary>
    [ObservableProperty]
    private bool _isFilterEmpty;

    [ObservableProperty]
    private WordEntry? _selectedWord;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteWordCommand))]
    [NotifyCanExecuteChangedFor(nameof(PlayAudioCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveTranslationCommand))]
    private bool _hasSelection;

    [ObservableProperty]
    private bool _hasWords;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SearchCommand))]
    [NotifyCanExecuteChangedFor(nameof(LearnNewWordCommand))]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand))]
    [NotifyCanExecuteChangedFor(nameof(RedoCommand))]
    private bool _isBusy;

    public DictionaryViewModel(
        IWordRepository db,
        IDictionaryApiService api,
        IDatamuseApiService datamuse,
        ITranslationApiService translator,
        EmbeddedDictionaryService embedded,
        ReverseTranslationService reverse,
        ISettingsStore settings,
        DictionaryExporter exporter,
        RandomWordSource randomSource,
        AudioPlayerService audio,
        DialogService dialogs)
    {
        _db = db;
        _api = api;
        _datamuse = datamuse;
        _translator = translator;
        _embedded = embedded;
        _reverse = reverse;
        _settings = settings;
        _exporter = exporter;
        _randomSource = randomSource;
        _audio = audio;
        _dialogs = dialogs;
    }

    /// <summary>Загружает слова при старте приложения.</summary>
    public Task InitializeAsync() => RefreshAsync();

    partial void OnSelectedWordChanged(WordEntry? value) => HasSelection = value != null;

    partial void OnLanguageFilterIndexChanged(int value) => ApplyLanguageFilter();

    // ===== Поиск =====

    private bool CanSearch() => !IsBusy && !string.IsNullOrWhiteSpace(SearchText);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private async Task SearchAsync() => await LookupAndSaveAsync(SearchText.Trim());

    /// <summary>
    /// Язык для операций в словаре: выбранный фильтр по языку,
    /// а при «Все языки» — язык обучения из настроек.
    /// </summary>
    private string CurrentDictionaryLanguage()
    {
        if (LanguageFilterIndex > 0 && LanguageFilterIndex <= LearningLanguages.Supported.Length)
            return LearningLanguages.Supported[LanguageFilterIndex - 1].Code;

        return _settings.Settings.LearningLanguage;
    }

    /// <summary>
    /// «Учить новое слово»: выбираем случайное частотное слово языка из фильтра
    /// (или языка обучения), которого ещё нет в словарике, и сохраняем с переводом.
    /// </summary>
    private bool CanLearnNewWord() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanLearnNewWord))]
    private async Task LearnNewWordAsync()
    {
        var language = CurrentDictionaryLanguage();
        var known = _allWords.Where(w => w.Language == language).Select(w => w.Word);
        var candidate = _randomSource.GetRandomWord(known, null, language);
        if (candidate == null)
        {
            StatusService.Instance.Status =
                $"Все {_randomSource.Words(language).Count} слов ({LearningLanguages.NameOf(language)}) встроенного списка уже в словарике — впечатляет!";
            return;
        }

        SearchText = candidate.Word;
        SearchCommand.NotifyCanExecuteChanged();
        await LookupAndSaveAsync(candidate.Word, language);
    }

    /// <summary>Общий путь «найти слово и сохранить в словарик» (поиск и «новое слово»).</summary>
    private async Task LookupAndSaveAsync(string term, string? language = null)
    {
        if (term.Length == 0) return;

        language ??= CurrentDictionaryLanguage();
        ErrorMessage = string.Empty;
        IsBusy = true;
        try
        {
            // запрос по-русски — обратный поиск: русское слово → слово на языке фильтра
            if (TranslationText.HasCyrillic(term))
            {
                var found = await ReverseLookupAndSaveAsync(term, language);
                if (!found)
                {
                    ErrorMessage = $"Не нашёл перевод «{term}» на {LearningLanguages.NameOf(language)}. " +
                                   "Попробуйте другое слово или выберите язык в фильтре.";
                    StatusService.Instance.Status = "Готово";
                }
                return;
            }

            StatusService.Instance.Status = $"Ищу «{term}» в словаре…";

            // уже в словарике на этом языке — просто показываем карточку
            var existing = (await _db.GetAllWordsAsync())
                .FirstOrDefault(w => w.Word == term.ToLowerInvariant() && w.Language == language);
            if (existing != null)
            {
                LanguageFilterIndex = FilterIndexForLanguage(existing.Language);
                await RefreshAsync();
                SelectedWord = Words.FirstOrDefault(w => w.Word == existing.Word) ?? existing;
                StatusService.Instance.Status =
                    $"«{existing.Word}» уже в словарике (коробка {existing.LeitnerBox}/5)";
                return;
            }

            WordEntry entry;
            if (language == "en")
            {
                var apiEntry = await _api.LookupWordAsync(term);
                if (apiEntry == null)
                {
                    ErrorMessage = $"Слово «{term}» не найдено в Free Dictionary API. " +
                                   "Проверьте написание и подключение к интернету.";
                    StatusService.Instance.Status = "Готово";
                    return;
                }

                entry = apiEntry;
                entry.Language = language;

                // дополняем синонимами из Datamuse, если определение их не дало
                if (string.IsNullOrWhiteSpace(entry.Synonyms))
                {
                    var synonyms = await _datamuse.GetSynonymsAsync(entry.Word);
                    if (synonyms.Count > 0)
                        entry.Synonyms = string.Join(", ", synonyms);
                }
            }
            else
            {
                // Неанглийские слова: фонетика/определение из встроенного CEFR-списка,
                // перевод на русский — из встроенного словаря (с сетевым fallback).
                // Слово обязано существовать в словаре этого языка и не быть английским
                // (в MUSE-словарях есть английский шум: например, update в es/de-словаре).
                var candidate = _randomSource.FindWord(term, language);
                var knownForeign = candidate != null ||
                                   (_embedded.HasWord(term, language) && !_embedded.HasWord(term, "en"));
                if (!knownForeign)
                {
                    ErrorMessage = $"Слово «{term}» не найдено в словаре " +
                                   $"{LearningLanguages.NameOf(language)}. Проверьте написание " +
                                   "или выберите другой язык в фильтре.";
                    StatusService.Instance.Status = "Готово";
                    return;
                }

                var translation = await _translator.TranslateAsync(term, language);
                entry = new WordEntry
                {
                    Word = term.ToLowerInvariant(),
                    Language = language,
                    Phonetic = candidate?.Phonetic ?? string.Empty,
                    Definition = candidate?.Definition ?? string.Empty,
                    Translation = translation ?? string.Empty
                };
            }

            // перевод на русский — эталон для автопроверки во флешкартах
            if (string.IsNullOrWhiteSpace(entry.Translation))
            {
                var translation = await _translator.TranslateAsync(entry.Word, language);
                if (!string.IsNullOrWhiteSpace(translation))
                    entry.Translation = translation;
            }

            await SnapshotForUndoAsync();
            await _db.SaveWordAsync(entry);
            LanguageFilterIndex = FilterIndexForLanguage(entry.Language);
            await RefreshAsync();
            SelectedWord = Words.FirstOrDefault(w => w.Word == entry.Word);
            StatusService.Instance.Status = $"Добавлено «{entry.Word}» ({LearningLanguages.NameOf(language)})";
        }
        catch (Exception ex)
        {
            ErrorMessage = "Ошибка: " + ex.Message;
            StatusService.Instance.Status = "Готово";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Обратный поиск: русское слово → слово на языке фильтра.
    /// Кандидаты из встроенного словаря ранжируются по CEFR-списку (частотные слова выше),
    /// для английского карточка дополняется из Free Dictionary API.
    /// </summary>
    private async Task<bool> ReverseLookupAndSaveAsync(string russianTerm, string language)
    {
        var russian = russianTerm.Trim().ToLowerInvariant();
        StatusService.Instance.Status =
            $"Ищу, как сказать «{russian}» на {LearningLanguages.NameOf(language)}…";

        var candidates = await _reverse.FindWordsAsync(russian, language);
        if (candidates.Count == 0) return false;

        var best = candidates
            .Select(w => (Word: w.Trim().ToLowerInvariant(), Cefr: _randomSource.FindWord(w, language)))
            .Where(x => x.Word.Length > 0)
            .OrderBy(x => x.Cefr is null ? 1 : 0)
            .ThenBy(x => x.Cefr?.Level ?? "ZZ")
            .ThenBy(x => x.Word.Length)
            .Select(x => x.Word)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(best)) return false;

        var existing = (await _db.GetAllWordsAsync())
            .FirstOrDefault(w => w.Word == best && w.Language == language);
        if (existing != null)
        {
            LanguageFilterIndex = FilterIndexForLanguage(existing.Language);
            await RefreshAsync();
            SelectedWord = Words.FirstOrDefault(w => w.Word == existing.Word) ?? existing;
            StatusService.Instance.Status =
                $"«{existing.Word}» уже в словарике — перевод: {existing.Translation}";
            return true;
        }

        var cefr = _randomSource.FindWord(best, language);
        var apiEntry = language == "en" ? await _api.LookupWordAsync(best) : null;

        var entry = new WordEntry
        {
            Word = best,
            Language = language,
            Phonetic = !string.IsNullOrWhiteSpace(apiEntry?.Phonetic)
                ? apiEntry!.Phonetic
                : cefr?.Phonetic ?? string.Empty,
            Definition = !string.IsNullOrWhiteSpace(apiEntry?.Definition)
                ? apiEntry!.Definition
                : cefr?.Definition ?? string.Empty,
            PartOfSpeech = apiEntry?.PartOfSpeech ?? string.Empty,
            Example = apiEntry?.Example ?? string.Empty,
            Synonyms = apiEntry?.Synonyms ?? string.Empty,
            AudioUrl = apiEntry?.AudioUrl ?? string.Empty,
            Translation = russian
        };

        await SnapshotForUndoAsync();
        await _db.SaveWordAsync(entry);
        LanguageFilterIndex = FilterIndexForLanguage(entry.Language);
        await RefreshAsync();
        SelectedWord = Words.FirstOrDefault(w => w.Word == entry.Word);
        StatusService.Instance.Status =
            $"Добавлено «{entry.Word}» ({LearningLanguages.NameOf(language)}) — перевод: {russian}";
        return true;
    }

    /// <summary>Ставит фокус в поле поиска (меню «Словарь → Найти слово»).</summary>
    [RelayCommand]
    private void FocusSearch() => SearchFocusRequested?.Invoke();

    // ===== Список =====

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            _allWords = await _db.GetAllWordsAsync();
            HasWords = _allWords.Count > 0;
            ApplyLanguageFilter();
        }
        catch (Exception ex)
        {
            ErrorMessage = "Не удалось загрузить словарик: " + ex.Message;
        }
    }

    /// <summary>Индекс фильтра для языка (0 — «Все языки»).</summary>
    private static int FilterIndexForLanguage(string? code)
    {
        var index = Array.FindIndex(LearningLanguages.Supported, s => s.Code == code);
        return index < 0 ? 0 : index + 1;
    }

    /// <summary>
    /// Применяет фильтр по языку и сортирует список: сначала по языку
    /// (в порядке поддерживаемых), внутри языка — по алфавиту.
    /// </summary>
    private void ApplyLanguageFilter()
    {
        var selectedWord = SelectedWord?.Word;
        var code = LanguageFilterIndex > 0 && LanguageFilterIndex <= LearningLanguages.Supported.Length
            ? LearningLanguages.Supported[LanguageFilterIndex - 1].Code
            : null;

        var languageOrder = LearningLanguages.Supported
            .Select((lang, index) => (lang.Code, Index: index))
            .ToDictionary(x => x.Code, x => x.Index);

        var filtered = _allWords
            .Where(w => code == null || w.Language == code)
            .OrderBy(w => languageOrder.TryGetValue(w.Language ?? string.Empty, out var i) ? i : int.MaxValue)
            .ThenBy(w => w.Word, StringComparer.OrdinalIgnoreCase);

        Words.Clear();
        foreach (var word in filtered) Words.Add(word);
        IsFilterEmpty = Words.Count == 0 && _allWords.Count > 0;

        // сохраняем выделение, если слово ещё есть в отфильтрованном списке
        SelectedWord = selectedWord == null
            ? null
            : Words.FirstOrDefault(w => w.Word == selectedWord);
    }

    // ===== Удаление =====

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task DeleteWordAsync()
    {
        var word = SelectedWord;
        if (word == null) return;

        if (!await _dialogs.ConfirmAsync("Удаление слова",
                $"Удалить слово «{word.Word}» из словарика?"))
            return;

        await SnapshotForUndoAsync();
        await _db.DeleteWordAsync(word);
        await RefreshAsync();
        StatusService.Instance.Status = $"Удалено «{word.Word}»";
    }

    // ===== Перевод =====

    /// <summary>Сохранить перевод выбранного слова (эталон для автопроверки).</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task SaveTranslationAsync()
    {
        var word = SelectedWord;
        if (word == null) return;

        word.Translation = (word.Translation ?? string.Empty).Trim();
        await _db.SaveWordAsync(word); // Id != 0 → обновление
        StatusService.Instance.Status = $"Перевод для «{word.Word}» сохранён: «{word.Translation}»";
    }

    /// <summary>Воспроизвести озвучку выбранного слова (mp3 из словарного API).</summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task PlayAudioAsync()
    {
        var word = SelectedWord;
        if (word == null) return;

        StatusService.Instance.Status = $"Воспроизвожу озвучку «{word.Word}»…";
        try
        {
            await _audio.PlayAsync(word.AudioUrl, word.Word, word.Language);
            StatusService.Instance.Status = $"Озвучка «{word.Word}»";
        }
        catch (Exception ex)
        {
            StatusService.Instance.Status = "Не удалось воспроизвести аудио: " + ex.Message;
        }
    }

    // ===== Экспорт / импорт (состояние приложения) =====

    [RelayCommand]
    private async Task ExportAsync()
    {
        var path = await _dialogs.PickSaveFileAsync("wordly-dictionary.json");
        if (path == null) return;

        try
        {
            var words = await _db.GetAllWordsAsync();
            var count = await _exporter.ExportAsync(words, path);
            StatusService.Instance.Status = $"Экспортировано слов: {count} → {path}";
        }
        catch (Exception ex)
        {
            await _dialogs.InfoAsync("Экспорт не удался", ex.Message);
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        var path = await _dialogs.PickOpenFileAsync();
        if (path == null) return;

        try
        {
            await SnapshotForUndoAsync();
            var added = await _exporter.ImportIntoAsync(_db, path);
            await RefreshAsync();
            StatusService.Instance.Status = added > 0
                ? $"Импортировано новых слов: {added} ({Path.GetFileName(path)})"
                : "Новых слов нет — все уже были в словарике";
        }
        catch (Exception ex)
        {
            await _dialogs.InfoAsync("Импорт не удался", ex.Message);
        }
    }

    /// <summary>«Новый словарик»: очищает текущий словарик (с подтверждением).</summary>
    [RelayCommand]
    private async Task NewAsync()
    {
        if (!await _dialogs.ConfirmAsync("Новый словарик",
                "Очистить текущий словарик и начать новый? " +
                "Чтобы не потерять слова, сначала сохраните их в JSON (Ctrl+S)."))
            return;

        await SnapshotForUndoAsync();
        foreach (var word in await _db.GetAllWordsAsync())
            await _db.DeleteWordAsync(word);

        await RefreshAsync();
        StatusService.Instance.Status = "Создан новый словарик";
    }

    // ===== История правок (undo / redo) =====

    private bool CanUndo() => !IsBusy && _undoStack.Count > 0;
    private bool CanRedo() => !IsBusy && _redoStack.Count > 0;

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private async Task UndoAsync()
    {
        if (_undoStack.Count == 0) return;

        var snapshot = _undoStack.Pop();
        _redoStack.Push(await _db.GetAllWordsAsync());
        await RestoreSnapshotAsync(snapshot);
        NotifyHistoryChanged();
        StatusService.Instance.Status = "Действие отменено";
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private async Task RedoAsync()
    {
        if (_redoStack.Count == 0) return;

        var snapshot = _redoStack.Pop();
        _undoStack.Push(await _db.GetAllWordsAsync());
        await RestoreSnapshotAsync(snapshot);
        NotifyHistoryChanged();
        StatusService.Instance.Status = "Действие повторено";
    }

    private void NotifyHistoryChanged()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Сохраняет снимок словарика перед изменением и сбрасывает «Повторить».</summary>
    private async Task SnapshotForUndoAsync()
    {
        _undoStack.Push(await _db.GetAllWordsAsync());
        _redoStack.Clear();
        NotifyHistoryChanged();
    }

    /// <summary>Восстанавливает состояние словарика из снимка.</summary>
    private async Task RestoreSnapshotAsync(List<WordEntry> snapshot)
    {
        var current = await _db.GetAllWordsAsync();
        var keepIds = snapshot.Select(w => w.Id).ToHashSet();

        // слова, которых не было в снимке — удаляем
        foreach (var word in current.Where(w => !keepIds.Contains(w.Id)))
            await _db.DeleteWordAsync(word);

        // слова из снимка — восстанавливаем или обновляем
        foreach (var snap in snapshot)
        {
            var existing = await _db.GetWordAsync(snap.Word);
            if (existing == null)
            {
                await _db.SaveWordAsync(snap); // вставка с исходным Id (AUTOINCREMENT не переиспользует ключи)
            }
            else
            {
                CopyFields(snap, existing);
                await _db.SaveWordAsync(existing);
            }
        }

        await RefreshAsync();
    }

    private static void CopyFields(WordEntry from, WordEntry to)
    {
        to.Definition = from.Definition;
        to.PartOfSpeech = from.PartOfSpeech;
        to.Phonetic = from.Phonetic;
        to.AudioUrl = from.AudioUrl;
        to.Example = from.Example;
        to.Synonyms = from.Synonyms;
        to.AddedAt = from.AddedAt;
        to.LeitnerBox = from.LeitnerBox;
        to.NextReviewAt = from.NextReviewAt;
        to.TimesShown = from.TimesShown;
        to.TimesCorrect = from.TimesCorrect;
        to.Note = from.Note;
    }
}
