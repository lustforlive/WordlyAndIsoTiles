using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Wordly.Core.Data;
using Wordly.Core.Services;
using Wordly.Core.Settings;
using Wordly.Core.Storage;
using Wordly.Core.SpacedRepetition;
using Wordly.Gui.Services;
using Wordly.Gui.ViewModels;
using Wordly.Gui.Views;

namespace Wordly.Gui;

public partial class App : Application
{
    /// <summary>Контейнер зависимостей приложения.</summary>
    public IServiceProvider? Services { get; private set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Services = ConfigureServices();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = Services.GetRequiredService<MainWindow>();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Сборка графа объектов. Пути к файлам состояния те же, что у консольной версии:
    /// ~/.wordly/settings.json и ~/.wordly/wordly.db3 — GUI и CLI работают с одними данными.
    /// </summary>
    private static IServiceProvider ConfigureServices()
    {
        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wordly");
        Directory.CreateDirectory(appDataDir);

        // 1. Настройки: читаем до создания окна, чтобы применить тему при старте.
        // ConfigureAwait(false) обязателен: вызов идёт с UI-потока до старта цикла
        // событий, и захваченный SynchronizationContext иначе даёт дедлок.
        var settingsStore = new JsonSettingsStore(Path.Combine(appDataDir, "settings.json"));
        settingsStore.ReloadAsync().ConfigureAwait(false).GetAwaiter().GetResult();

        var dbPath = !string.IsNullOrWhiteSpace(settingsStore.Settings.DatabasePath)
            ? settingsStore.Settings.DatabasePath
            : Path.Combine(appDataDir, "wordly.db3");

        ThemeHelper.Apply(settingsStore.Settings.Theme);

        var services = new ServiceCollection();

        // Ядро Wordly.Core — один и тот же код, что использует консольная версия
        services.AddSingleton<ISettingsStore>(settingsStore);
        services.AddSingleton(sp => sp.GetRequiredService<ISettingsStore>().Settings);
        services.AddSingleton<IWordRepository>(_ => new WordlyDatabase(dbPath));
        services.AddSingleton<LeitnerScheduler>();
        services.AddSingleton(_ =>
        {
            // User-Agent обязателен: CDN словарного API блокирует запросы без него (403)
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (compatible; Wordly/1.0)");
            return http;
        });
        services.AddSingleton<CardSessionBuilder>();
        services.AddSingleton<IDictionaryApiService, DictionaryApiService>();
        services.AddSingleton<IDatamuseApiService, DatamuseApiService>();
        services.AddSingleton<EmbeddedDictionaryService>();
        services.AddSingleton(sp => new MyMemoryTranslationService(sp.GetRequiredService<HttpClient>()));
        services.AddSingleton(sp => new GoogleTranslateService(sp.GetRequiredService<HttpClient>()));
        services.AddSingleton<ITranslationApiService>(sp => new FallbackTranslationService(
            sp.GetRequiredService<EmbeddedDictionaryService>(), // мгновенный офлайн-словарь — главный источник
            sp.GetRequiredService<MyMemoryTranslationService>(),
            sp.GetRequiredService<GoogleTranslateService>()));
        services.AddSingleton<ReverseTranslationService>();
        services.AddSingleton<RandomWordSource>();
        services.AddSingleton<DictionaryExporter>();

        // Сервисы GUI
        services.AddSingleton<StatusService>(StatusService.Instance);
        services.AddSingleton<AudioPlayerService>();
        services.AddSingleton<DialogService>();

        // ViewModels
        services.AddSingleton<DictionaryViewModel>();
        services.AddSingleton<FlashcardsViewModel>();
        services.AddSingleton<StatsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();

        // Окна
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider();
    }
}
