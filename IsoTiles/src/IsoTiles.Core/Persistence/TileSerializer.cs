using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using IsoTiles.Core.Models;

namespace IsoTiles.Core.Persistence;

/// <summary>
/// Сохранение и загрузка тайла в собственный JSON-формат (*.isotile.json).
/// Каждый примитив снабжён полем "kind", по которому конвертер восстанавливает
/// конкретный тип. Неизвестный тип примитива — ошибка с понятным сообщением.
/// </summary>
public static class TileSerializer
{
    public const string FileExtension = ".isotile.json";
    public const string FormatVersion = "1";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { ShapeBaseConverter.Instance }
    };

    private static readonly JsonSerializerOptions PlainOptions = new()
    {
        Converters = { ShapeBaseConverter.Instance }
    };

    public static void Save(TileDocument document, string path)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(document, Options);
        File.WriteAllText(path, json);
    }

    public static TileDocument Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!File.Exists(path))
            throw new FileNotFoundException("Файл тайла не найден.", path);

        var json = File.ReadAllText(path);
        var document = JsonSerializer.Deserialize<TileDocument>(json, Options)
                       ?? throw new InvalidDataException($"Не удалось разобрать файл тайла: {path}");
        return document;
    }

    /// <summary>Глубокая копия тайла (через ту же сериализацию — без общих ссылок на слои и примитивы).</summary>
    public static TileDocument Clone(TileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var json = JsonSerializer.Serialize(document, Options);
        return JsonSerializer.Deserialize<TileDocument>(json, Options)
               ?? throw new InvalidDataException("Не удалось скопировать тайл.");
    }
}

/// <summary>
/// Полиморфный JSON-конвертер примитивов: пишет поле "kind" и восстанавливает
/// конкретный подкласс ShapeBase при чтении.
/// </summary>
public sealed class ShapeBaseConverter : JsonConverter<ShapeBase>
{
    static ShapeBaseConverter() { }

    public static ShapeBaseConverter Instance { get; } = new();

    private static readonly JsonSerializerOptions PlainOptions = new();

    public override ShapeBase? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;

        var kind = root.TryGetProperty("kind", out var kindElement)
            ? kindElement.GetString()
            : null;

        ShapeBase shape = kind switch
        {
            ShapeKinds.Polygon => new PolygonShape(),
            ShapeKinds.Line => new LineShape(),
            ShapeKinds.Ellipse => new EllipseShape(),
            ShapeKinds.Box => new BoxShape(),
            ShapeKinds.Pyramid => new PyramidShape(),
            ShapeKinds.Wall => new WallShape(),
            ShapeKinds.Arc => new ArcShape(),
            _ => throw new InvalidDataException(
                $"Неизвестный тип примитива: \"{kind}\". Файл повреждён или создан более новой версией программы.")
        };

        // Переносим все поля из JSON в свойства конкретного типа
        var node = JsonNode.Parse(root.GetRawText());
        if (node is JsonObject obj)
        {
            obj.Remove("kind");
            var restored = JsonSerializer.Deserialize(obj.ToJsonString(), shape.GetType(), PlainOptions);
            if (restored is ShapeBase result) return result;
        }

        return shape;
    }

    public override void Write(Utf8JsonWriter writer, ShapeBase value, JsonSerializerOptions options)
    {
        // Сериализуем конкретный тип, затем добавляем поле "kind" в начало
        var node = JsonSerializer.SerializeToNode(value, value.GetType(), PlainOptions) as JsonObject
                   ?? throw new InvalidDataException($"Не удалось сериализовать примитив {value.GetType().Name}.");

        var withKind = new JsonObject { ["kind"] = value.Kind.ToLowerInvariant() };
        foreach (var prop in node) withKind.Add(prop.Key, prop.Value?.DeepClone());

        withKind.WriteTo(writer);
    }
}

/// <summary>Имена типов примитива в JSON.</summary>
public static class ShapeKinds
{
    public const string Polygon = "polygon";
    public const string Line = "line";
    public const string Ellipse = "ellipse";
    public const string Box = "box";
    public const string Pyramid = "pyramid";
    public const string Wall = "wall";
    public const string Arc = "arc";
}
