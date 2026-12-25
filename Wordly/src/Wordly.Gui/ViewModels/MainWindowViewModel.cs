using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Wordly.Gui.ViewModels;

/// <summary>
/// ViewModel главного окна: агрегирует разделы, текст статусбара
/// и команды меню (выход, справка, переход по вкладкам).
/// </summary>
public partial class MainWindowViewModel : ObservableObject
{
    private readonly DialogService _dialogs;

    public StatusService Status { get; }
    public DictionaryViewModel Dictionary { get; }
    public FlashcardsViewModel Flashcards { get; }
    public StatsViewModel Stats { get; }
    public SettingsViewModel Settings { get; }

    /// <summary>Запрос на переключение вкладки (обрабатывает MainWindow).</summary>
    public event Action<TabKind>? ShowTabRequested;

    /// <summary>Запрос на закрытие приложения.</summary>
    public event Action? ExitRequested;

    public MainWindowViewModel(
        StatusService status,
        DictionaryViewModel dictionary,
        FlashcardsViewModel flashcards,
        StatsViewModel stats,
        SettingsViewModel settings,
        DialogService dialogs)
    {
        Status = status;
        Dictionary = dictionary;
        Flashcards = flashcards;
        Stats = stats;
        Settings = settings;
        _dialogs = dialogs;
    }

    [RelayCommand]
    private void ShowTab(TabKind kind) => ShowTabRequested?.Invoke(kind);

    [RelayCommand]
    private void ShowHelp() => ShowTabRequested?.Invoke(TabKind.Help);

    [RelayCommand]
    private void Exit() => ExitRequested?.Invoke();

    [RelayCommand]
    private async Task AboutAsync() =>
        await _dialogs.InfoAsync("О программе",
            "Wordly 1.0.0 — приложение для изучения английских слов.\n\n" +
            "Поиск слов через Free Dictionary API и Datamuse, флешкарты " +
            "с интервальным повторением по алгоритму Лейтнера, экспорт/импорт словарика.\n\n" +
            "Учебный проект по дисциплине «Основы разработки мобильных приложений».");
}
