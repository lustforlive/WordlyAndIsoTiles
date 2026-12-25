using IsoTiles.Core.Models;

namespace IsoTiles.Core.Samples;

/// <summary>Готовая сцена-пример из нескольких тайлов.</summary>
public sealed record SampleSceneInfo(
    string Key,
    string Title,
    Func<SceneDocument> Create);

/// <summary>
/// Готовые сцены из нескольких тайлов — примеры сборки цельных объектов:
/// дороги и городского квартала с дорожной сетью, зданиями и парком.
/// </summary>
public static class SampleScenes
{
    public const string RoadSceneKey = "road-scene";
    public const string RoadSceneTitle = "Дорога из тайлов";
    public const string CitySceneKey = "city-scene";
    public const string CitySceneTitle = "Город из тайлов";

    /// <summary>Все встроенные сцены в порядке показа в меню и CLI.</summary>
    public static IReadOnlyList<SampleSceneInfo> All { get; } =
    [
        new(RoadSceneKey, RoadSceneTitle, CreateRoadScene),
        new(CitySceneKey, CitySceneTitle, CreateCityScene)
    ];

    /// <summary>Находит сцену-пример по ключу (без учёта регистра).</summary>
    public static SampleSceneInfo? Find(string key) =>
        All.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Ключи сцен через запятую — для подсказок CLI и меню.</summary>
    public static string KeyList => string.Join(", ", All.Select(x => x.Key));

    /// <summary>
    /// Дорога из шести тайлов: три прямых участка вдоль X, поворот и
    /// два прямых участка вдоль Y (локальный поворот тайла на 90°).
    /// </summary>
    public static SceneDocument CreateRoadScene()
    {
        var scene = new SceneDocument
        {
            Name = RoadSceneTitle,
            Background = "#F2EFE9"
        };

        scene.Placements.Add(new TilePlacement
        {
            GridX = 0, GridY = 0, Rotation = 0, Tile = SampleTiles.CreateRoadStraight()
        });
        scene.Placements.Add(new TilePlacement
        {
            GridX = 1, GridY = 0, Rotation = 0, Tile = SampleTiles.CreateRoadStraight()
        });
        scene.Placements.Add(new TilePlacement
        {
            GridX = 2, GridY = 0, Rotation = 0, Tile = SampleTiles.CreateRoadStraight()
        });
        scene.Placements.Add(new TilePlacement
        {
            GridX = 3, GridY = 0, Rotation = 0, Tile = SampleTiles.CreateRoadTurn()
        });
        scene.Placements.Add(new TilePlacement
        {
            GridX = 3, GridY = -1, Rotation = 90, Tile = SampleTiles.CreateRoadStraight()
        });
        scene.Placements.Add(new TilePlacement
        {
            GridX = 3, GridY = -2, Rotation = 90, Tile = SampleTiles.CreateRoadStraight()
        });

        return scene;
    }

    /// <summary>
    /// Город из 35 тайлов на сетке 7×5: замкнутая кольцевая дорога с поворотами,
    /// двумя пересечениями с центральной улицей (Т-образные и крестовый перекрёсток),
    /// а в кварталах — все варианты городского дома, фонтан, дерево и уголок с изгородью.
    /// </summary>
    public static SceneDocument CreateCityScene()
    {
        var scene = new SceneDocument
        {
            Name = CitySceneTitle,
            Background = "#F2EFE9"
        };

        void Add(int x, int y, TileDocument tile, int rotation = 0) =>
            scene.Placements.Add(new TilePlacement
            {
                GridX = x,
                GridY = y,
                Rotation = rotation,
                Tile = tile
            });

        // ===== Кольцевая дорога по периметру 7×5 =====
        // Углы: 0° соединяет запад+север, 90° — север+восток,
        // 180° — восток+юг, 270° — юг+запад.
        Add(0, 0, SampleTiles.CreateRoadTurn(), 180);
        Add(6, 0, SampleTiles.CreateRoadTurn(), 270);
        Add(6, 4, SampleTiles.CreateRoadTurn(), 0);
        Add(0, 4, SampleTiles.CreateRoadTurn(), 90);

        // Верхняя и нижняя стороны кольца (вдоль X); в середине — Т-образные съезды внутрь.
        Add(1, 0, SampleTiles.CreateRoadStraight(), 0);
        Add(2, 0, SampleTiles.CreateRoadStraight(), 0);
        Add(3, 0, SampleTiles.CreateRoadTee(), 0);       // ответвление на +Y (внутрь)
        Add(4, 0, SampleTiles.CreateRoadStraight(), 0);
        Add(5, 0, SampleTiles.CreateRoadStraight(), 0);

        Add(1, 4, SampleTiles.CreateRoadStraight(), 0);
        Add(2, 4, SampleTiles.CreateRoadStraight(), 0);
        Add(3, 4, SampleTiles.CreateRoadTee(), 180);     // ответвление на -Y (внутрь)
        Add(4, 4, SampleTiles.CreateRoadStraight(), 0);
        Add(5, 4, SampleTiles.CreateRoadStraight(), 0);

        // Левая и правая стороны кольца (вдоль Y); в середине — Т-образные съезды внутрь.
        Add(0, 1, SampleTiles.CreateRoadStraight(), 90);
        Add(0, 2, SampleTiles.CreateRoadTee(), 270);     // ответвление на +X (вправо)
        Add(0, 3, SampleTiles.CreateRoadStraight(), 90);

        Add(6, 1, SampleTiles.CreateRoadStraight(), 90);
        Add(6, 2, SampleTiles.CreateRoadTee(), 90);      // ответвление на -X (влево)
        Add(6, 3, SampleTiles.CreateRoadStraight(), 90);

        // ===== Центральные улицы: крест в центре (3;2) =====
        Add(1, 2, SampleTiles.CreateRoadStraight(), 0);
        Add(2, 2, SampleTiles.CreateRoadStraight(), 0);
        Add(3, 2, SampleTiles.CreateRoadCross(), 0);
        Add(4, 2, SampleTiles.CreateRoadStraight(), 0);
        Add(5, 2, SampleTiles.CreateRoadStraight(), 0);

        Add(3, 1, SampleTiles.CreateRoadStraight(), 90);
        Add(3, 3, SampleTiles.CreateRoadStraight(), 90);

        // ===== Кварталы внутри кольца =====
        // Верхний левый квартал: высотный дом с шатром и дом с бассейном.
        Add(1, 1, SampleTiles.CreateCityBuildingWithTower());
        Add(2, 1, SampleTiles.CreateCityBuildingWithPool());

        // Верхний правый квартал: городской дом и дом с навесом.
        Add(4, 1, SampleTiles.CreateCityBuilding());
        Add(5, 1, SampleTiles.CreateCityBuildingWithAwning());

        // Нижний левый квартал: сквер с деревом и уголком изгороди.
        Add(1, 3, SampleTiles.CreateTree());
        Add(2, 3, SampleTiles.CreateHedgeCorner());

        // Нижний правый квартал: фонтан и дом с колоннадой.
        Add(4, 3, SampleTiles.CreateFountain());
        Add(5, 3, SampleTiles.CreateCityBuildingWithColumns());

        return scene;
    }
}
