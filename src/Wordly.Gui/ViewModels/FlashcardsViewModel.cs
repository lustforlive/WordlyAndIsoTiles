using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Wordly.Core.Settings;
using Wordly.Core.SpacedRepetition;
using Wordly.Gui.Services;

namespace Wordly.Gui.ViewModels;

/// <summary>Фаза карточки в режиме ввода перевода.</summary>
public enum ReviewPhase
{
    /// <summary>Показано английское слово, ждём ввод перевода.</summary>
    Question,

    /// <summary>Ответ проверен, показан вердикт и правильный ответ.</summary>
    Feedback
}

/// <summary>
/// ViewModel режима флешкарт. Основной режим — автопроверка: показывается
/// английское слово, пользователь печатает русский перевод, приложение
/// проверяет ответ (TranslationChecker) и двигает слово по коробкам Лейтнера.
/// Дополнительно — классические карточки-самопроверка («знаю» / «не знаю»).
/// Очередь: слова из-за повторения, если пусто — последние добавленные.
/// </summary>
public partial class FlashcardsViewModel : ObservableObject
{
    private readonly IWordRepository _db;
    private readonly ISettingsStore _settingsStore;
    private readonly CardSessionBuilder _sessionBuilder;
    private readonly AudioPlayerService _audio;

    private List<WordEntry> _queue = [];
    private int _index = -1;

    [ObservableProperty]
    private WordEntry? _currentCard;

    /// <summary>Новая карточка из открытого API или повторение сохранённого слова.</summary>
    [ObservableProperty]
    private string _cardBadge = string.Empty;

    /// <summary>Есть активная сессия с карточками.</summary>
    [ObservableProperty]
    private bool _hasCards;

    /// <summary>Ответ показан (флип-режим: карточка перевернута).</summary>
    [ObservableProperty]
    private bool _isRevealed;

    /// <summary>Текущая фаза в режиме ввода перевода.</summary>
    [ObservableProperty]
    private ReviewPhase _phase = ReviewPhase.Question;

    /// <summary>Вводимый пользователем перевод.</summary>
    [ObservableProperty]
    private string _inputText = string.Empty;

    // Вердикт после проверки
    [ObservableProperty]
    private string _verdictTitle = string.Empty;

    [ObservableProperty]
    private IBrush _verdictBrush = Brushes.Transparent;

    [ObservableProperty]
    private string _correctAnswerText = string.Empty;

    /// <summary>Английское определение — показывается в вердикте, когда эталонного перевода нет.</summary>
    [ObservableProperty]
    private string _definitionText = string.Empty;

    /// <summary>У эталона не оказалось перевода — показываем определение и подсказку.</summary>
    [ObservableProperty]
    private bool _showNoTranslationHint;

    /// <summary>У текущей карточки есть эталонный перевод (иначе «Не знаю» не имеет смысла).</summary>
    [ObservableProperty]
    private bool _hasTranslation;

    // Счётчики сессии
    [ObservableProperty]
    private string _remainingText = "0";

    [ObservableProperty]
    private string _sessionCorrectText = "0";

    [ObservableProperty]
    private string _sessionAnsweredText = "0";

    // Текст карточки
    [ObservableProperty]
    private string _frontText = "Загружаем карточки…";

    [ObservableProperty]
    private double _frontFontSize = 24;

    [ObservableProperty]
    private string _phoneticQuestionText = string.Empty;

    [ObservableProperty]
    private string _hintText = string.Empty;

    [ObservableProperty]
    private string _revealText = string.Empty;

    [ObservableProperty]
    private string _phoneticText = string.Empty;

    [ObservableProperty]
    private string _exampleText = string.Empty;

    [ObservableProperty]
    private string _boxText = "Новые слова приходят из открытого API, повторения — из вашего словарика.";

    /// <summary>Автопроверка: пользователь печатает перевод (сохраняется в настройках).</summary>
    [ObservableProperty]
    private bool _typeAnswerMode = true;

    /// <summary>Направление карточки во флип-режиме (сохраняется в настройках).</summary>
    [ObservableProperty]
    private bool _wordToFront = true;

    /// <summary>Уровень языка (CEFR) для новых слов (сохраняется в настройках).</summary>
    [ObservableProperty]
    private string _wordLevel = "A1";

    /// <summary>Язык карточек для изучения (сохраняется в настройках).</summary>
    [ObservableProperty]
    private int _learningLanguageIndex;

    /// <summary>Доступные уровни для ComboBox.</summary>
    public static readonly string[] LevelNames = ["A1", "A2", "B1", "B2", "C1", "C2"];

    /// <summary>Названия языков карточек для ComboBox.</summary>
    public static string[] LanguageNames => LearningLanguages.Names;

    // Видимость секций карточки (обновляется при смене фазы/режима)
    [ObservableProperty]
    private bool _showTypingQuestion;

    [ObservableProperty]
    private bool _showTypingFeedback;

    [ObservableProperty]
    private bool _showFlipCard;

    public FlashcardsViewModel(
        IWordRepository db,
        ISettingsStore settingsStore,
        CardSessionBuilder sessionBuilder,
        AudioPlayerService audio)
    {
        _db = db;
        _settingsStore = settingsStore;
        _sessionBuilder = sessionBuilder;
        _audio = audio;
    }

    /// <summary>
    /// Начинает новую сессию: слова из-за повторения, затем недавние,
    /// затем новые слова из открытого API (фишка: всегда есть карточка).
    /// </summary>
    [RelayCommand]
    private async Task StartSessionAsync()
    {
        var settings = _settingsStore.Settings;
        WordToFront = settings.WordToFront;
        TypeAnswerMode = settings.TypeAnswerMode;
        WordLevel = settings.WordLevel;
        LearningLanguageIndex = IndexOfLearningLanguage(settings.LearningLanguage);

        StatusService.Instance.Status = "Готовим карточки…";
        _queue = await _sessionBuilder.BuildSessionAsync(
            Math.Clamp(settings.CardsPerSession, 1, 50), settings.WordLevel, settings.LearningLanguage);
        _index = -1;
        SessionCorrectText = "0";
        SessionAnsweredText = "0";
        HasCards = _queue.Count > 0;
        UpdateCounters();

        if (!HasCards)
        {
            Phase = ReviewPhase.Question;
            FrontText = "Карточки не загрузились";
            FrontFontSize = 22;
            BoxText = "Новые слова приходят из открытого API — проверьте подключение к интернету и нажмите «Начать сессию». Сохранённые слова появятся, когда придёт время их повторения.";
            RefreshVisibility();
            StatusService.Instance.Status = "Нет карточек: словарик пуст и API недоступен";
            return;
        }

        var newCount = _queue.Count(w => w.Id == 0);
        StatusService.Instance.Status =
            $"Сессия: {_queue.Count} карточек · язык карточек: {LearningLanguages.NameOf(settings.LearningLanguage)}" +
            (newCount > 0 ? $" · новых из API: {newCount}" : string.Empty);
        AdvanceToNextCard();
    }

    /// <summary>Переход к следующей карточке очереди (или завершение сессии).</summary>
    private void AdvanceToNextCard()
    {
        _index++;
        if (_index >= _queue.Count)
        {
            FinishSession();
            return;
        }

        InputText = string.Empty;
        Phase = ReviewPhase.Question;
        ShowCurrent();
    }

    /// <summary>Проверить введённый перевод (Enter или кнопка «Проверить»).</summary>
    [RelayCommand]
    private async Task CheckAsync()
    {
        if (!CanCheck()) return;

        var card = CurrentCard!;
        var input = InputText.Trim();

        // У слова ещё нет перевода — запоминаем введённый как эталон
        if (string.IsNullOrWhiteSpace(card.Translation))
        {
            if (input.Length == 0)
            {
                HintText = "Введите перевод — он сохранится как эталон для проверки.";
                return;
            }

            card.Translation = input.ToLowerInvariant();
            await ApplyAnswerAsync(card, isCorrect: true); // первый показ засчитываем
            ShowFeedback("Перевод запомнен!", Brushes.MediumSeaGreen, card.Translation, card);
            StatusService.Instance.Status = $"Перевод для «{card.Word}» сохранён";
            return;
        }

        var result = TranslationChecker.Check(input, card.Translation);
        await ApplyAnswerAsync(card, result.IsCorrect);

        var (title, brush) = result.Verdict switch
        {
            TranslationVerdict.Correct => ("Верно!", Brushes.MediumSeaGreen),
            TranslationVerdict.Typo => ("Почти! Опечатка:", Brushes.DarkOrange),
            _ => ("Неверно", Brushes.IndianRed)
        };
        ShowFeedback(title, brush, result.MatchedAnswer, card);
        StatusService.Instance.Status =
            $"«{card.Word}» — {title.Replace("!", string.Empty)} (коробка {card.LeitnerBox}/5)";
    }

    /// <summary>«Не знаю» в режиме ввода: показать ответ, слово вернётся в первую коробку.</summary>
    [RelayCommand]
    private async Task GiveUpAsync()
    {
        if (!CanCheck()) return;

        var card = CurrentCard!;
        await ApplyAnswerAsync(card, isCorrect: false);
        SessionAnsweredText = (int.Parse(SessionAnsweredText) + 1).ToString();

        // эталонного перевода нет — показываем определение, а не «Неверно»
        if (string.IsNullOrWhiteSpace(card.Translation))
            ShowFeedback("Определение слова", Brushes.DarkOrange, string.Empty, card);
        else
            ShowFeedback("Неверно", Brushes.IndianRed, card.Translation, card);
        StatusService.Instance.Status = $"«{card.Word}» — не знал (коробка {card.LeitnerBox}/5)";
    }

    private bool CanCheck() => HasCards && Phase == ReviewPhase.Question && CurrentCard != null;

    /// <summary>
    /// Применить ответ: новое слово (Id = 0) при первом ответе сохраняется в базу,
    /// затем результат двигает слово по коробкам Лейтнера.
    /// </summary>
    private async Task ApplyAnswerAsync(WordEntry card, bool isCorrect)
    {
        if (card.Id == 0)
        {
            await _db.SaveWordAsync(card);
            StatusService.Instance.Status = $"Новое слово «{card.Word}» добавлено в словарик";
        }

        await _db.UpdateReviewAsync(card, isCorrect);
    }

    /// <summary>Следующая карточка (Enter на этапе отзыва).</summary>
    [RelayCommand]
    private async Task NextAsync()
    {
        if (!HasCards || Phase != ReviewPhase.Feedback) return;

        AdvanceToNextCard();
    }

    /// <summary>Воспроизвести озвучку текущей карточки (mp3 из словарного API).</summary>
    [RelayCommand]
    private async Task PlayAudioAsync()
    {
        var card = CurrentCard;
        if (card == null) return;

        try
        {
            StatusService.Instance.Status = $"Воспроизвожу озвучку «{card.Word}»…";
            await _audio.PlayAsync(card.AudioUrl, card.Word, card.Language);
            StatusService.Instance.Status = $"Озвучка «{card.Word}»";
        }
        catch (Exception ex)
        {
            StatusService.Instance.Status = "Не удалось воспроизвести аудио: " + ex.Message;
        }
    }

    /// <summary>Перевернуть карточку (флип-режим самопроверки).</summary>
    [RelayCommand]
    private void Flip() => IsRevealed = true;

    /// <summary>Ответ «знаю» — слово поднимается на коробку выше (флип-режим).</summary>
    [RelayCommand]
    private async Task KnowAsync() => await AnswerAsync(isCorrect: true);

    /// <summary>Ответ «не знаю» — слово возвращается в первую коробку (флип-режим).</summary>
    [RelayCommand]
    private async Task DontKnowAsync() => await AnswerAsync(isCorrect: false);

    private async Task AnswerAsync(bool isCorrect)
    {
        if (!HasCards || !IsRevealed || _index < 0 || _index >= _queue.Count) return;

        var card = _queue[_index];
        await ApplyAnswerAsync(card, isCorrect);

        if (isCorrect)
            SessionCorrectText = (int.Parse(SessionCorrectText) + 1).ToString();
        SessionAnsweredText = (int.Parse(SessionAnsweredText) + 1).ToString();

        _index++;
        IsRevealed = false;
        UpdateCounters();

        if (_index >= _queue.Count)
            FinishSession();
        else
            ShowCurrent();
    }

    private void FinishSession()
    {
        HasCards = false;
        var total = _queue.Count;
        var correct = int.Parse(SessionCorrectText);
        FrontText = "Сессия завершена";
        FrontFontSize = 28;
        HintText = string.Empty;
        RevealText = string.Empty;
        PhoneticText = string.Empty;
        PhoneticQuestionText = string.Empty;
        ExampleText = string.Empty;
        BoxText = $"Верно: {correct} из {total}. Слова с ошибками вернутся в карточки раньше остальных.";
        RefreshVisibility();
        StatusService.Instance.Status = $"Сессия завершена: {correct}/{total}";
    }

    /// <summary>Готовит тексты текущей карточки (вопрос) с учётом режима.</summary>
    private void ShowCurrent()
    {
        if (_index < 0 || _index >= _queue.Count) return; // защита от выхода за очередь

        var card = _queue[_index];
        CurrentCard = card;
        IsRevealed = false;
        var kind = card.Id == 0 ? "Новое слово из открытого API" : "Повторение";
        CardBadge = $"{kind} · ответ по-русски";
        HasTranslation = !string.IsNullOrWhiteSpace(card.Translation);
        UpdateCounters();

        if (TypeAnswerMode)
        {
            FrontText = card.Word;
            FrontFontSize = 40;
            PhoneticQuestionText = card.Phonetic;
            HintText = string.IsNullOrWhiteSpace(card.Translation)
                ? "У этого слова пока нет перевода — введите свой, он сохранится как эталон."
                : "Введите перевод и нажмите «Проверить».";
            Phase = ReviewPhase.Question;
        }
        else
        {
            Phase = ReviewPhase.Question;
            if (WordToFront)
            {
                FrontText = card.Word;
                FrontFontSize = 40;
                RevealText = card.Definition;
                PhoneticText = card.Phonetic;
                ExampleText = string.IsNullOrWhiteSpace(card.Example) ? string.Empty : "Пример: " + card.Example;
            }
            else
            {
                FrontText = card.Definition;
                FrontFontSize = 20;
                RevealText = card.Word;
                PhoneticText = card.Phonetic;
                ExampleText = card.PartOfSpeech;
            }
        }

        RefreshVisibility();
    }

    /// <summary>Показать вердикт проверки и правильный ответ.</summary>
    private void ShowFeedback(string title, IBrush brush, string answer, WordEntry card)
    {
        VerdictTitle = title;
        VerdictBrush = brush;
        CorrectAnswerText = answer;
        DefinitionText = card.Definition;
        ShowNoTranslationHint = string.IsNullOrWhiteSpace(answer);
        Phase = ReviewPhase.Feedback;
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        ShowTypingQuestion = HasCards && TypeAnswerMode && Phase == ReviewPhase.Question;
        ShowTypingFeedback = HasCards && TypeAnswerMode && Phase == ReviewPhase.Feedback;
        ShowFlipCard = HasCards && !TypeAnswerMode;
    }

    private void UpdateCounters()
    {
        // осталось карточек в очереди, включая текущую
        RemainingText = Math.Max(0, _queue.Count - _index).ToString();
    }

    /// <summary>Сохраняет переключение режима проверки в настройки.</summary>
    partial void OnTypeAnswerModeChanged(bool value)
    {
        if (_settingsStore.Settings.TypeAnswerMode == value) return;

        _settingsStore.Settings.TypeAnswerMode = value;
        _ = SaveSettingsAsync();

        // перерисовать текущую карточку в новом режиме
        if (HasCards && _index >= 0 && _index < _queue.Count)
        {
            InputText = string.Empty;
            ShowCurrent();
        }
        else
        {
            RefreshVisibility();
        }
    }

    /// <summary>Сохраняет выбранный уровень и начинает новую сессию с ним.</summary>
    partial void OnWordLevelChanged(string value)
    {
        if (_settingsStore.Settings.WordLevel == value) return;

        _settingsStore.Settings.WordLevel = value;
        _ = SaveSettingsAsync();
        _ = StartSessionCommand.ExecuteAsync(null); // сразу карточки нового уровня
    }

    /// <summary>
    /// Смена языка карточек: сохраняется в настройках, сессия начинается заново
    /// — слова выбранного языка, ответы по-прежнему вводятся по-русски.
    /// </summary>
    partial void OnLearningLanguageIndexChanged(int value)
    {
        var code = LearningLanguages.Supported[value].Code;
        if (_settingsStore.Settings.LearningLanguage == code) return;

        _settingsStore.Settings.LearningLanguage = code;
        _ = OnLearningLanguageChangedAsync();
    }

    private async Task OnLearningLanguageChangedAsync()
    {
        StatusService.Instance.Status =
            $"Язык карточек: {LearningLanguages.NameOf(_settingsStore.Settings.LearningLanguage)}. Обновляю сессию…";

        try
        {
            await _settingsStore.SaveAsync();
        }
        catch
        {
            // сбой сохранения не должен останавливать приложение
        }

        await StartSessionCommand.ExecuteAsync(null); // новая сессия на выбранном языке
    }

    private static int IndexOfLearningLanguage(string code) =>
        Math.Max(0, Array.FindIndex(LearningLanguages.Supported, s => s.Code == code.ToLowerInvariant()));

    /// <summary>Сохраняет переключение направления карточки в настройки.</summary>
    partial void OnWordToFrontChanged(bool value)
    {
        if (_settingsStore.Settings.WordToFront == value) return;

        _settingsStore.Settings.WordToFront = value;
        _ = SaveSettingsAsync();

        // перерисовать текущую карточку с новой стороны (если сессия идёт)
        if (HasCards && _index >= 0 && _index < _queue.Count)
            ShowCurrent();
    }

    private async Task SaveSettingsAsync()
    {
        try
        {
            await _settingsStore.SaveAsync();
        }
        catch
        {
            // сохранение настроек не должно ломать сессию флешкарт
        }
    }
}
