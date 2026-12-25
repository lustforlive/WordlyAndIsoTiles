using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using IsoTiles.Core.Persistence;

namespace IsoTiles.Gui;

public partial class App : Application
{
    public static AppSettingsStore SettingsStore { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);

        // Настройки хранятся рядом с профилем пользователя (состояние переживает перезапуск)
        SettingsStore = new AppSettingsStore(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".isotiles", "settings.json"));
        SettingsStore.Load();
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
            desktop.ShutdownRequested += (_, _) => SettingsStore.Save();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Применить сохранённую тему.</summary>
    public void ApplyTheme()
    {
        RequestedThemeVariant = SettingsStore.Settings.Theme switch
        {
            "light" => Avalonia.Styling.ThemeVariant.Light,
            "dark" => Avalonia.Styling.ThemeVariant.Dark,
            _ => Avalonia.Styling.ThemeVariant.Default
        };
    }
}
