using System.Text.Json;
using System.Text.Json.Serialization;
using Wordly.Core.Models;

namespace Wordly.Core.Settings;

/// <summary>
/// Хранение настроек в JSON-файле. Файл можно указать через параметры
/// командной строки (--settings), поэтому CLI и MAUI могут работать
/// с разными профилями из одной и той же библиотеки.
/// </summary>
public class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;

    public AppSettings Settings { get; private set; } = AppSettings.Default;

    public JsonSettingsStore(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
    }

    /// <summary>Заново загружает настройки из файла; если файла нет — настройки по умолчанию.</summary>
    public async Task ReloadAsync()
    {
        if (!File.Exists(_filePath))
        {
            Settings = AppSettings.Default;
            return;
        }

        try
        {
            await using var stream = File.OpenRead(_filePath);
            Settings = await JsonSerializer.DeserializeAsync<AppSettings>(stream, JsonOptions).ConfigureAwait(false)
                       ?? AppSettings.Default;
        }
        catch (JsonException)
        {
            // повреждённый файл — возвращаемся к значениям по умолчанию
            Settings = AppSettings.Default;
        }
    }

    /// <summary>Сохраняет настройки в JSON-файл.</summary>
    public async Task SaveAsync()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(_filePath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        await using var stream = File.Create(_filePath);
        await JsonSerializer.SerializeAsync(stream, Settings, JsonOptions).ConfigureAwait(false);
    }
}
