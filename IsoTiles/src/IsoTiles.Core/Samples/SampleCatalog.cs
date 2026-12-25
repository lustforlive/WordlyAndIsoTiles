using IsoTiles.Core.Models;

namespace IsoTiles.Core.Samples;

/// <summary>
/// Каталог встроенных примеров: единый источник для меню GUI, команды CLI
/// <c>example</c> и тестов. Ключ — короткое имя для командной строки.
/// </summary>
public sealed record SampleTileInfo(
    string Key,
    string Title,
    string Category,
    Func<TileDocument> Create);

public static class SampleCatalog
{
    /// <summary>Все встроенные примеры в порядке показа в меню.</summary>
    public static IReadOnlyList<SampleTileInfo> All { get; } =
    [
        new("house", "Домик", "Основные", SampleTiles.CreateHouse),
        new("plate", "Плита", "Основные", SampleTiles.CreatePlate),

        new("road", "Перекрёсток", "Дороги", SampleTiles.CreateRoad),
        new("straight", "Прямая дорога", "Дороги", SampleTiles.CreateRoadStraight),
        new("tee", "Т-образный перекрёсток", "Дороги", SampleTiles.CreateRoadTee),
        new("cross", "Перекрёсток на плите", "Дороги", SampleTiles.CreateRoadCross),
        new("turn", "Поворот дороги", "Дороги", SampleTiles.CreateRoadTurn),

        new("fountain", "Фонтан", "Вода", SampleTiles.CreateFountain),
        new("pool", "Бассейн", "Вода", SampleTiles.CreatePool),
        new("pool-edge", "Бассейн у края", "Вода", SampleTiles.CreatePoolEdge),
        new("pool-corner", "Бассейн в углу", "Вода", SampleTiles.CreatePoolCorner),

        new("tree", "Дерево", "Парк", SampleTiles.CreateTree),
        new("lawn", "Газон", "Парк", SampleTiles.CreateLawn),
        new("hedge", "Газон с изгородью", "Парк", SampleTiles.CreateHedge),
        new("hedge-corner", "Уголок с изгородью", "Парк", SampleTiles.CreateHedgeCorner),
        new("bushes", "Кустарник", "Парк", SampleTiles.CreateBushes),

        new("city", "Городской дом", "Здания", SampleTiles.CreateCityBuilding),
        new("city-pool", "Дом с бассейном", "Здания", SampleTiles.CreateCityBuildingWithPool),
        new("city-awning", "Дом с навесом", "Здания", SampleTiles.CreateCityBuildingWithAwning),
        new("city-tower", "Дом с шатром", "Здания", SampleTiles.CreateCityBuildingWithTower),
        new("city-columns", "Дом с колоннадой", "Здания", SampleTiles.CreateCityBuildingWithColumns),

        new("fence", "Забор", "Мелочи", SampleTiles.CreateFence),
        new("arch", "Арка", "Мелочи", SampleTiles.CreateArch),
        new("solar", "Солнечные панели", "Мелочи", SampleTiles.CreateSolarPanels)
    ];

    /// <summary>Находит пример по ключу (без учёта регистра).</summary>
    public static SampleTileInfo? Find(string key) =>
        All.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

    /// <summary>Создаёт пример по ключу или возвращает null.</summary>
    public static TileDocument? Create(string key) => Find(key)?.Create();

    /// <summary>Ключи через запятую — для подсказок CLI.</summary>
    public static string KeyList => string.Join(", ", All.Select(x => x.Key));
}
