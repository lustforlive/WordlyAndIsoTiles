using System.Text.Json;
using IsoTiles.Core.History;
using IsoTiles.Core.Models;

namespace IsoTiles.Core.Persistence;

/// <summary>
/// Сохранение и загрузка сцены из нескольких тайлов (*.isoscene.json).
/// Формат — обычный JSON с массивом размещений Placements; каждый тайл
/// внутри использует тот же полиморфный конвертер примитивов, что и *.isotile.json.
/// </summary>
public static class SceneSerializer
{
    public const string FileExtension = ".isoscene.json";

    public static void Save(SceneDocument scene, string path)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        scene.Format = SceneDocument.FormatMarker;
        scene.Placements ??= new();
        foreach (var placement in scene.Placements)
            placement.Tile ??= new TileDocument();

        var json = JsonSerializer.Serialize(scene, IsoTilesJson.Options);
        File.WriteAllText(path, json);
    }

    public static SceneDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
            throw new FileNotFoundException("Файл сцены не найден.", path);

        var json = File.ReadAllText(path);
        var scene = JsonSerializer.Deserialize<SceneDocument>(json, IsoTilesJson.Options)
                    ?? throw new InvalidDataException($"Не удалось разобрать файл сцены: {path}");

        if (!string.IsNullOrWhiteSpace(scene.Format)
            && !scene.Format.Equals(SceneDocument.FormatMarker, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Неизвестный формат сцены «{scene.Format}»: ожидается «{SceneDocument.FormatMarker}».");
        }

        scene.Format = SceneDocument.FormatMarker;
        scene.Placements ??= new();
        foreach (var placement in scene.Placements)
            placement.Tile ??= new TileDocument();

        return scene;
    }

    /// <summary>
    /// Определяет, является ли файл сценой: по расширению *.isoscene.json
    /// или по наличию массива Placements в JSON (не читает файл целиком в память).
    /// </summary>
    public static bool LooksLikeScene(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        if (path.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase)) return true;
        if (!File.Exists(path)) return false;

        try
        {
            using var stream = File.OpenRead(path);
            using var doc = JsonDocument.Parse(stream);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;

            if (doc.RootElement.TryGetProperty("Placements", out var placements)
                && placements.ValueKind == JsonValueKind.Array)
                return true;

            if (doc.RootElement.TryGetProperty("Format", out var format)
                && format.GetString()?.Equals(SceneDocument.FormatMarker, StringComparison.OrdinalIgnoreCase) == true)
                return true;
        }
        catch (JsonException)
        {
            // Пусть основная загрузка сообщит понятную ошибку формата.
        }
        catch (IOException)
        {
            return false;
        }

        return false;
    }

    /// <summary>Загружает тайл (*.isotile.json) или сцену (*.isoscene.json) в единую сцену.</summary>
    public static SceneDocument LoadAny(string path)
    {
        if (LooksLikeScene(path)) return Load(path);
        return SceneDocument.FromTile(TileSerializer.Load(path));
    }
}
