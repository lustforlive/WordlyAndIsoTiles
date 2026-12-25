using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Wordly.Core.Models;

namespace Wordly.Gui;

/// <summary>Применение темы оформления из настроек к Avalonia-приложению.</summary>
public static class ThemeHelper
{
    /// <summary>Устанавливает RequestedThemeVariant согласно настройкам (вызывается при старте и переключении).</summary>
    public static void Apply(AppTheme theme)
    {
        if (Application.Current is not { } app) return;

        app.RequestedThemeVariant = theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    /// <summary>Человекочитаемые названия тем для ComboBox.</summary>
    public static string ToRussian(this AppTheme theme) => theme switch
    {
        AppTheme.Light => "Светлая",
        AppTheme.Dark => "Тёмная",
        _ => "Системная"
    };
}

/// <summary>
/// Диалоги приложения: выбор файлов для экспорта/импорта (StorageProvider)
/// и простые окна подтверждения/сообщения. Окно-владелец задаётся главным окном
/// через SetOwner, чтобы ViewModel могли создаваться раньше окна.
/// </summary>
public class DialogService
{
    private Window? _owner;

    private static readonly FilePickerFileType JsonFiles = new("JSON-файлы")
    {
        Patterns = ["*.json"],
        MimeTypes = ["application/json"]
    };

    /// <summary>Задаёт окно-владельца диалогов.</summary>
    public void SetOwner(Window owner) => _owner = owner;

    /// <summary>Диалог сохранения файла словарика. Возвращает путь или null, если отменили.</summary>
    public async Task<string?> PickSaveFileAsync(string suggestedName)
    {
        if (_owner is not { } owner) return null;

        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Сохранить словарик",
            SuggestedFileName = suggestedName,
            FileTypeChoices = [JsonFiles]
        });
        return file?.Path.LocalPath;
    }

    /// <summary>Диалог выбора JSON-файла словарика. Возвращает путь или null, если отменили.</summary>
    public async Task<string?> PickOpenFileAsync()
    {
        if (_owner is not { } owner) return null;

        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Открыть словарик",
            AllowMultiple = false,
            FileTypeFilter = [JsonFiles]
        });
        return files.Count > 0 ? files[0].Path.LocalPath : null;
    }

    /// <summary>Вопрос «да/нет». true — пользователь подтвердил.</summary>
    public Task<bool> ConfirmAsync(string title, string message) =>
        ShowDialogAsync(title, message, [("Да", true), ("Отмена", false)]);

    /// <summary>Информационное окно с кнопкой «ОК».</summary>
    public Task InfoAsync(string title, string message) =>
        ShowDialogAsync(title, message, [("ОК", true)]);

    private async Task<bool> ShowDialogAsync(string title, string message,
        IReadOnlyList<(string Text, bool Value)> buttons)
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
            MinWidth = 360,
            MaxWidth = 540
        };
        dialog.Content = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 460
                },
                BuildButtonPanel(buttons, result, dialog)
            }
        };

        if (_owner is { } owner)
            await dialog.ShowDialog(owner);
        else
            dialog.Show();
        return await result.Task;
    }

    private static StackPanel BuildButtonPanel(IReadOnlyList<(string Text, bool Value)> buttons,
        TaskCompletionSource<bool> result, Window dialog)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8
        };
        foreach (var (text, value) in buttons)
        {
            var button = new Button { Content = text, Padding = new Thickness(18, 6) };
            button.Click += (_, _) =>
            {
                result.TrySetResult(value);
                dialog.Close();
            };
            panel.Children.Add(button);
        }
        return panel;
    }
}
