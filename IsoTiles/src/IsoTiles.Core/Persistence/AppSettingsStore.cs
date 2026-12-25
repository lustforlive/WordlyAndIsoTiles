using System.Text.Json;
using System.Text.Json.Serialization;

namespace IsoTiles.Core.Persistence;

/// <summary>
/// Пользовательские настройки приложения: тема, режимы просмотра, размеры окна,
/// путь к последнему открытому тайлу. Хранятся в JSON — состояние приложения
/// переживает перезапуск (требование курса).
/// </summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = "system";   // system | light | dark

    public bool ShowGrid { get; set; } = true;

    public double Explode { get; set; }             // 0..1 — разнесение слоёв

    public double Zoom { get; set; } = 1.0;

    /// <summary>Разворот ракурса в градусах: 0, 90, 180 или 270.</summary>
    public int ViewRotation { get; set; }

    public string Background { get; set; } = "transparent";

    /// <summary>Путь к тайлу, открытому в последний раз (восстанавливаем при старте).</summary>
    public string? LastTilePath { get; set; }

    public double WindowWidth { get; set; } = 1200;
    public double WindowHeight { get; set; } = 800;
}

/// <summary>Загрузка/сохранение настроек в JSON-файл.</summary>
public sealed class AppSettingsStore
{
    private readonly string _path;

    public AppSettings Settings { get; private set; } = new();

    public AppSettingsStore(string path)
    {
        _path = path;
    }

    public void Load()
    {
        if (!File.Exists(_path))
        {
            Settings = new AppSettings();
            return;
        }

        try
        {
            Settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings();
        }
        catch (JsonException)
        {
            Settings = new AppSettings();
        }
    }

    public void Save()
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(_path, JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true }));
    }
}
