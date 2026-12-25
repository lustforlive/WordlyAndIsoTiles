using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Wordly.Core.Data;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Wordly.Core.Settings;

namespace Wordly.Gui.ViewModels;

/// <summary>
/// ViewModel раздела «Настройки»: тема (применяется сразу), размер сессии
/// и направление карточек. Сохранение — кнопкой «Сохранить».
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsStore _store;

    /// <summary>Названия тем для ComboBox (индексы совпадают с AppTheme).</summary>
    public static readonly string[] ThemeNames = ["Системная", "Светлая", "Тёмная"];

    [ObservableProperty]
    private int _selectedThemeIndex;

    [ObservableProperty]
    private double _cardsPerSession = 10;

    [ObservableProperty]
    private bool _wordToFront = true;

    [ObservableProperty]
    private bool _typeAnswerMode = true;

    [ObservableProperty]
    private string _wordLevel = "A1";

    [ObservableProperty]
    private int _learningLanguageIndex;

    /// <summary>Смена языка карточек: после сохранения сессия перезапускается со словами выбранного языка.</summary>
    public event Action<string>? LearningLanguageChanged;

    private readonly IWordRepository _db;

    public SettingsViewModel(ISettingsStore store, IWordRepository db)
    {
        _store = store;
        _db = db;
    }

    /// <summary>Считывает настройки из хранилища (при старте и при открытии вкладки).</summary>
    public void LoadFromStore()
    {
        var s = _store.Settings;
        SelectedThemeIndex = (int)s.Theme;
        CardsPerSession = Math.Clamp(s.CardsPerSession, 1, 50);
        WordToFront = s.WordToFront;
        TypeAnswerMode = s.TypeAnswerMode;
        WordLevel = s.WordLevel;
        LearningLanguageIndex = Math.Max(0, Array.FindIndex(
            LearningLanguages.Supported, t => t.Code == s.LearningLanguage.ToLowerInvariant()));
    }

    /// <summary>
    /// Язык карточек: применяется и сохраняется сразу, сессия перезапускается
    /// со словами выбранного языка (ответ по-прежнему вводится по-русски).
    /// </summary>
    partial void OnLearningLanguageIndexChanged(int value)
    {
        var code = LearningLanguages.Supported[Math.Clamp(value, 0, LearningLanguages.Supported.Length - 1)].Code;
        if (_store.Settings.LearningLanguage == code) return;

        _store.Settings.LearningLanguage = code;
        _ = ApplyLearningLanguageAsync(code);
    }

    private async Task ApplyLearningLanguageAsync(string code)
    {
        try
        {
            await _store.SaveAsync();
            LearningLanguageChanged?.Invoke(code);
            StatusService.Instance.Status =
                $"Язык карточек: {LearningLanguages.NameOf(code)} — сессия обновлена";
        }
        catch (Exception ex)
        {
            StatusService.Instance.Status = "Не удалось сменить язык: " + ex.Message;
        }
    }

    /// <summary>Тема применяется к приложению сразу при переключении и сохраняется сразу
    /// (иначе при переключении вкладок LoadFromStore возвращает сохранённую тему).</summary>
    partial void OnSelectedThemeIndexChanged(int value)
    {
        var theme = (AppTheme)Math.Clamp(value, 0, 2);
        ThemeHelper.Apply(theme);

        if (_store.Settings.Theme != theme)
        {
            _store.Settings.Theme = theme;
            _ = PersistThemeAsync();
        }
    }

    private async Task PersistThemeAsync()
    {
        try
        {
            await _store.SaveAsync();
            StatusService.Instance.Status = "Тема изменена и сохранена";
        }
        catch (Exception ex)
        {
            StatusService.Instance.Status = "Не удалось сохранить тему: " + ex.Message;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var s = _store.Settings;
        s.Theme = (AppTheme)Math.Clamp(SelectedThemeIndex, 0, 2);
        s.CardsPerSession = (int)Math.Clamp(CardsPerSession, 1, 50);
        s.WordToFront = WordToFront;
        s.TypeAnswerMode = TypeAnswerMode;
        s.WordLevel = WordLevel;
        s.LearningLanguage = LearningLanguages.Supported[Math.Clamp(LearningLanguageIndex, 0, LearningLanguages.Supported.Length - 1)].Code;

        try
        {
            await _store.SaveAsync();
            ThemeHelper.Apply(s.Theme);
            StatusService.Instance.Status = "Настройки сохранены";
        }
        catch (Exception ex)
        {
            StatusService.Instance.Status = "Не удалось сохранить настройки: " + ex.Message;
        }
    }
}
