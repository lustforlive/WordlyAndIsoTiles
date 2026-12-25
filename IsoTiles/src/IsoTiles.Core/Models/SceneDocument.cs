using System.Text.Json.Serialization;

namespace IsoTiles.Core.Models;

/// <summary>
/// Экземпляр тайла, размещённый в сцене: клетка сетки (GridX, GridY),
/// собственный поворот на 90° и редактируемое содержимое тайла.
/// </summary>
public sealed class TilePlacement
{
    private int _rotation;

    /// <summary>Координата клетки по X в сетке сцены (целая).</summary>
    public int GridX { get; set; }

    /// <summary>Координата клетки по Y в сетке сцены (целая).</summary>
    public int GridY { get; set; }

    /// <summary>
    /// Поворот тайла на месте в градусах: 0, 90, 180 или 270.
    /// Значение нормализуется до ближайшего кратного 90° в диапазоне 0..270.
    /// </summary>
    public int Rotation
    {
        get => _rotation;
        set => _rotation = (((value / 90) % 4) + 4) % 4 * 90;
    }

    /// <summary>Поворот тайла в четверть-оборотах (0..3) — для IsoProjection.</summary>
    [JsonIgnore]
    public int QuarterTurns => Rotation / 90;

    /// <summary>Содержимое тайла в этой клетке.</summary>
    public TileDocument Tile { get; set; } = new();

    [JsonIgnore]
    public GridPoint SceneCellCenter => new(GridX + 0.5, GridY + 0.5);
}

/// <summary>
/// Сцена — несколько тайлов, разложенных по клеткам общей сетки.
/// Используется, чтобы собрать цельный объект (например, дорогу) из
/// отдельных тайлов; рендер, hit-test и экспорт PNG работают по всей сцене.
/// </summary>
public sealed class SceneDocument
{
    /// <summary>Маркер формата в JSON сцены.</summary>
    public const string FormatMarker = "isotiles-scene";

    public string Format { get; set; } = FormatMarker;

    public string Name { get; set; } = "Сцена";

    /// <summary>Цвет фона сцены (#RRGGBB, #AARRGGBB или "transparent").</summary>
    public string Background { get; set; } = "transparent";

    /// <summary>Размещённые в сцене тайлы.</summary>
    public List<TilePlacement> Placements { get; set; } = new();

    /// <summary>Возникает при изменении состава или расположения тайлов сцены.</summary>
    public event EventHandler? Changed;

    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Одиночный обычный тайл (одна клетка в (0; 0) без локального поворота):
    /// такие сцены можно сохранять в прежнем формате *.isotile.json.
    /// </summary>
    [JsonIgnore]
    public bool IsPlainSingleTile =>
        Placements.Count == 1
        && Placements[0].GridX == 0
        && Placements[0].GridY == 0
        && Placements[0].Rotation == 0;

    /// <summary>Границы занятых клеток сцены (включительно).</summary>
    public (int MinX, int MinY, int MaxX, int MaxY) Bounds()
    {
        if (Placements.Count == 0) return (0, 0, 0, 0);

        var minX = Placements.Min(p => p.GridX);
        var minY = Placements.Min(p => p.GridY);
        var maxX = Placements.Max(p => p.GridX);
        var maxY = Placements.Max(p => p.GridY);
        return (minX, minY, maxX, maxY);
    }

    /// <summary>Размер прямоугольной области, занимаемой тайлами, в клетках.</summary>
    [JsonIgnore]
    public (int Width, int Height) GridSize
    {
        get
        {
            var b = Bounds();
            return (Math.Max(1, b.MaxX - b.MinX + 1), Math.Max(1, b.MaxY - b.MinY + 1));
        }
    }

    /// <summary>Центр всей сцены в мировых координатах сетки (вокруг него идёт разворот вида).</summary>
    [JsonIgnore]
    public (double X, double Y) RotationCenter
    {
        get
        {
            if (Placements.Count == 0) return (0.5, 0.5);
            var b = Bounds();
            return ((b.MinX + b.MaxX + 1) / 2.0, (b.MinY + b.MaxY + 1) / 2.0);
        }
    }

    /// <summary>Оборачивает обычный тайл в сцену из одного экземпляра в клетке (0; 0).</summary>
    public static SceneDocument FromTile(TileDocument tile, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(tile);

        var scene = new SceneDocument
        {
            Name = name ?? tile.Name,
            Background = tile.Background
        };
        scene.Placements.Add(new TilePlacement
        {
            GridX = 0,
            GridY = 0,
            Rotation = 0,
            Tile = tile
        });
        return scene;
    }

    /// <summary>Добавляет тайл в сцену и поднимает <see cref="Changed"/>.</summary>
    public TilePlacement AddPlacement(TileDocument tile, int gridX = 0, int gridY = 0, int rotation = 0)
    {
        ArgumentNullException.ThrowIfNull(tile);

        var placement = new TilePlacement
        {
            GridX = gridX,
            GridY = gridY,
            Rotation = rotation,
            Tile = tile
        };
        Placements.Add(placement);
        NotifyChanged();
        return placement;
    }

    /// <summary>Удаляет экземпляр тайла из сцены.</summary>
    public bool RemovePlacement(TilePlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);

        var removed = Placements.Remove(placement);
        if (removed) NotifyChanged();
        return removed;
    }

    /// <summary>Экземпляр тайла, занимающий указанную клетку (или null).</summary>
    public TilePlacement? FindAt(int gridX, int gridY) =>
        Placements.FirstOrDefault(p => p.GridX == gridX && p.GridY == gridY);

    /// <summary>Свободна ли клетка сцены.</summary>
    public bool IsCellFree(int gridX, int gridY) => FindAt(gridX, gridY) == null;

    /// <summary>
    /// Переносит экземпляр тайла в другую клетку сцены, если она свободна
    /// (или совпадает с его текущей клеткой). Возвращает false, если клетка занята.
    /// </summary>
    public bool TryMovePlacement(TilePlacement placement, int gridX, int gridY)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (!Placements.Contains(placement)) return false;

        if (placement.GridX == gridX && placement.GridY == gridY) return true;

        var occupant = FindAt(gridX, gridY);
        if (occupant != null && !ReferenceEquals(occupant, placement)) return false;

        placement.GridX = gridX;
        placement.GridY = gridY;
        NotifyChanged();
        return true;
    }

    /// <summary>Суммарное количество примитивов во всех тайлах сцены.</summary>
    public int CountShapes() => Placements.Sum(p => p.Tile?.CountShapes() ?? 0);

    /// <summary>Суммарное количество слоёв во всех тайлах сцены.</summary>
    public int CountLayers() => Placements.Sum(p => p.Tile?.Layers.Count ?? 0);
}
