using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Wordly.Gui.ViewModels;

namespace Wordly.Gui.Views;

/// <summary>
/// Главное окно Wordly: меню, разделы приложения и горячие клавиши.
/// Горячие клавиши перехватываются на туннелирующей фазе KeyDown
/// и поддерживают как Control, так и Meta (⌘ на macOS).
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    /// <summary>
    /// Конструктор без параметров: требуется XAML-лоадеру времени выполнения
    /// (иначе предупреждение AVLN3001). Зависимости берём из контейнера App.Services.
    /// </summary>
    public MainWindow()
    {
        var services = (Application.Current as App)?.Services
            ?? throw new InvalidOperationException("Сервисы приложения ещё не инициализированы");

        _viewModel = services.GetRequiredService<MainWindowViewModel>();
        var dialogs = services.GetRequiredService<DialogService>();

        InitializeComponent();
        DataContext = _viewModel;

        dialogs.SetOwner(this);
        _viewModel.ShowTabRequested += SelectTab;
        _viewModel.ExitRequested += Close;

        // смена языка карточек в настройках: сразу пересобираем сессию
        _viewModel.Settings.LearningLanguageChanged += _ => Dispatcher.UIThread.Post(async () =>
            await _viewModel.Flashcards.StartSessionCommand.ExecuteAsync(null));

        // Туннелирующий обработчик клавиатуры: ловим клавиши раньше элементов управления
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);

        // Активацию вкладок откладываем через Dispatcher.UIThread.Post:
        // внутри SelectionChanged нельзя перестраивать списки
        Tabs.SelectionChanged += (_, _) =>
        {
            var tab = Tabs.SelectedItem as TabItem;
            Dispatcher.UIThread.Post(() => OnTabActivated(tab?.Tag as string));
        };

        Loaded += async (_, _) =>
        {
            await _viewModel.Dictionary.InitializeAsync();
            _viewModel.Settings.LoadFromStore();

            // Карточки — главный экран: сессия начинается сразу при запуске
            if (!_viewModel.Flashcards.HasCards)
                await _viewModel.Flashcards.StartSessionCommand.ExecuteAsync(null);
        };
    }

    // ===== Горячие клавиши =====

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        // Поддерживаем Control и Meta (⌘ на macOS) как эквивалентные модификаторы
        var hasModifier = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        var inTextBox = IsFocusInTextBox();

        switch (e.Key)
        {
            case Key.F1:
                e.Handled = true;
                SelectTab(TabKind.Help);
                return;

            case Key.N when hasModifier:
                e.Handled = true;
                _viewModel.Dictionary.NewCommand.Execute(null);
                return;

            case Key.O when hasModifier:
                e.Handled = true;
                _viewModel.Dictionary.ImportCommand.Execute(null);
                return;

            case Key.S when hasModifier:
                e.Handled = true;
                _viewModel.Dictionary.ExportCommand.Execute(null);
                return;

            case Key.Z when hasModifier:
                e.Handled = true;
                _viewModel.Dictionary.UndoCommand.Execute(null);
                return;

            case Key.Y when hasModifier:
                e.Handled = true;
                _viewModel.Dictionary.RedoCommand.Execute(null);
                return;
        }

        // Одиночные клавиши работают только когда фокус не в поле ввода
        if (inTextBox) return;

        switch (e.Key)
        {
            case Key.L when e.KeyModifiers == KeyModifiers.None:
                e.Handled = true;
                _viewModel.Dictionary.RefreshCommand.Execute(null);
                break;

            case Key.Delete
                when e.KeyModifiers == KeyModifiers.None
                     && _viewModel.Dictionary.DeleteWordCommand.CanExecute(null):
                e.Handled = true;
                _viewModel.Dictionary.DeleteWordCommand.Execute(null);
                break;
        }

        // Клавиши режима флешкарт
        if (CurrentTabKind() == TabKind.Flashcards && _viewModel.Flashcards.HasCards)
        {
            var cards = _viewModel.Flashcards;

            if (cards.TypeAnswerMode)
            {
                // Режим ввода перевода: Enter в поле обрабатывает сам TextBox.
                // Enter вне поля на фазе отзыва — «Далее».
                if (e.Key is Key.Enter && cards.Phase == ReviewPhase.Feedback)
                {
                    e.Handled = true;
                    cards.NextCommand.Execute(null);
                }
                return;
            }

            // Флип-режим: Space/Enter — перевернуть, 1 — знал, 2 — не знал
            if (!cards.IsRevealed && e.Key is Key.Space or Key.Enter)
            {
                e.Handled = true;
                cards.FlipCommand.Execute(null);
            }
            else if (cards.IsRevealed && e.Key is Key.D1 or Key.NumPad1)
            {
                e.Handled = true;
                cards.KnowCommand.Execute(null);
            }
            else if (cards.IsRevealed && e.Key is Key.D2 or Key.NumPad2)
            {
                e.Handled = true;
                cards.DontKnowCommand.Execute(null);
            }
        }
    }

    private bool IsFocusInTextBox()
    {
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        return focused is TextBox;
    }

    private TabKind CurrentTabKind() =>
        ((Tabs.SelectedItem as TabItem)?.Tag as string) switch
        {
            nameof(TabKind.Dictionary) => TabKind.Dictionary,
            nameof(TabKind.Flashcards) => TabKind.Flashcards,
            nameof(TabKind.Stats) => TabKind.Stats,
            nameof(TabKind.Settings) => TabKind.Settings,
            nameof(TabKind.Help) => TabKind.Help,
            _ => TabKind.Dictionary
        };

    // ===== Вкладки =====

    private void SelectTab(TabKind kind)
    {
        var item = Tabs.Items.OfType<TabItem>()
            .FirstOrDefault(t => t.Tag as string == kind.ToString());
        if (item != null)
            Tabs.SelectedItem = item;
    }

    /// <summary>Обновляет раздел при его открытии.</summary>
    private async void OnTabActivated(string? tag)
    {
        switch (tag)
        {
            case nameof(TabKind.Stats):
                // статистика всегда «свежая» при открытии вкладки
                await _viewModel.Stats.LoadCommand.ExecuteAsync(null);
                break;

            case nameof(TabKind.Flashcards):
                // продолжаем активную сессию; новую начинаем, только если сессии нет
                if (!_viewModel.Flashcards.HasCards)
                    await _viewModel.Flashcards.StartSessionCommand.ExecuteAsync(null);
                break;

            case nameof(TabKind.Settings):
                _viewModel.Settings.LoadFromStore();
                break;
        }
    }
}
