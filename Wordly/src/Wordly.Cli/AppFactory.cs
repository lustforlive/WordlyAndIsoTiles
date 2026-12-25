using Wordly.Core.Data;
using Wordly.Core.Services;
using Wordly.Core.Settings;
using Wordly.Core.Storage;

namespace Wordly.Cli;

/// <summary>
/// Составляет граф объектов Wordly.Core для работы из командной строки.
/// Пути к файлам состояния передаются параметрами (--db, --settings),
/// поэтому CLI и Avalonia-приложение могут работать с разными профилями
/// (а по умолчанию используют одни и те же файлы в ~/.wordly/).
/// </summary>
public static class AppFactory
{
    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".wordly");

    public static string DefaultDbPath => Path.Combine(DefaultDirectory, "wordly.db3");
    public static string DefaultSettingsPath => Path.Combine(DefaultDirectory, "settings.json");

    public static (IWordRepository Repository, ISettingsStore Settings, DictionaryExporter Exporter) Create(
        string? dbPath, string? settingsPath)
    {
        var settings = new JsonSettingsStore(settingsPath ?? DefaultSettingsPath);
        settings.ReloadAsync().GetAwaiter().GetResult();

        // путь к БД: из параметров командной строки → из настроек → значение по умолчанию
        var path = dbPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            var configured = settings.Settings.DatabasePath;
            path = !string.IsNullOrWhiteSpace(configured) ? configured : DefaultDbPath;
        }

        var db = new WordlyDatabase(path);

        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        IDictionaryApiService dictionaryApi = new DictionaryApiService(http);
        var exporter = new DictionaryExporter();

        return (db, settings, exporter);
    }
}
