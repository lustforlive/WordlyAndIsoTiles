using IsoTiles.Core.Models;

namespace IsoTiles.Core.Samples;

/// <summary>
/// Тайлы из большого референс-листа: дороги, бассейны, газоны с изгородями,
/// варианты городского дома, солнечные панели и мелкие объекты.
/// Все тайлы собираются из тех же примитивов, что доступны в редакторе.
/// </summary>
public static partial class SampleTiles
{
    // Палитра набора: бежевая плита-постамент, асфальт, вода, газон и изгородь.
    private const string PlateFill = "#E8E0CE";
    private const string PlateStroke = "#B09B6E";
    private const string PlateEdge = "#CFC8B8";
    private const string AsphaltFill = "#4D4D4D";
    private const string AsphaltStroke = "#333333";
    private const string WaterFill = "#7FB3D5";
    private const string WaterStroke = "#4F7C99";
    private const string WaterGlint = "#CFE8F5";
    private const string GrassFill = "#8BC34A";
    private const string GrassStroke = "#689F38";
    private const string HedgeFill = "#6FA043";
    private const string HedgeStroke = "#4C7A2B";
    private const string WallFill = "#B04A4A";
    private const string WallStroke = "#7A2626";
    private const string RoofFill = "#E8E0CE";
    private const string WindowFill = "#7FA7C9";
    private const string WindowStroke = "#4A6B8A";
    private const string DoorFill = "#5D4037";
    private const string DoorStroke = "#3E2723";
    private const string WoodFill = "#A97B50";
    private const string WoodStroke = "#6D4C33";
    private const string PanelFill = "#39424C";
    private const string PanelStroke = "#20262D";

    // ===== Дороги =====

    /// <summary>Пустая плита-постамент, на которой собираются остальные тайлы набора.</summary>
    public static TileDocument CreatePlate()
    {
        var doc = new TileDocument { Name = "Плита", Background = "#F2EFE9" };
        AddPlate(doc);
        return doc;
    }

    /// <summary>Прямая дорога: асфальтовая полоса вдоль оси X с пунктиром.</summary>
    public static TileDocument CreateRoadStraight()
    {
        var doc = new TileDocument { Name = "Прямая дорога", Background = "#F2EFE9" };
        AddPlate(doc);

        var asphalt = AddLayer(doc, "Асфальт", 0.12);
        // Заливка и обводка одним цветом: на стыке клеток полосы сливаются без шва,
        // а видимые края дороги задают светлые линии-бордюры.
        asphalt.Shapes.Add(Poly("Асфальт", AsphaltFill, AsphaltFill,
            new(0, 0.3), new(1, 0.3), new(1, 0.7), new(0, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр верхний", PlateEdge, 2, new(0, 0.3), new(1, 0.3)));
        asphalt.Shapes.Add(Line("Бордюр нижний", PlateEdge, 2, new(0, 0.7), new(1, 0.7)));
        AddDashes(asphalt, horizontal: true, 0.5);

        return doc;
    }

    /// <summary>Т-образный перекрёсток: сквозная полоса и ответвление к переднему краю.</summary>
    public static TileDocument CreateRoadTee()
    {
        var doc = new TileDocument { Name = "Т-образный перекрёсток", Background = "#F2EFE9" };
        AddPlate(doc);

        var asphalt = AddLayer(doc, "Асфальт", 0.12);
        asphalt.Shapes.Add(Poly("Асфальт", AsphaltFill, AsphaltFill,
            new(0, 0.3), new(1, 0.3), new(1, 0.7), new(0.7, 0.7),
            new(0.7, 1), new(0.3, 1), new(0.3, 0.7), new(0, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр верхний", PlateEdge, 2, new(0, 0.3), new(1, 0.3)));
        asphalt.Shapes.Add(Line("Бордюр нижний левый", PlateEdge, 2, new(0, 0.7), new(0.3, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр нижний правый", PlateEdge, 2, new(0.7, 0.7), new(1, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр левый", PlateEdge, 2, new(0.3, 0.7), new(0.3, 1)));
        asphalt.Shapes.Add(Line("Бордюр правый", PlateEdge, 2, new(0.7, 0.7), new(0.7, 1)));
        AddDashes(asphalt, horizontal: true, 0.5);
        // На ответвлении — тот же шаг пунктира (0.10 штрих / 0.10 промежуток):
        // штрихи 0.65…0.75 и 0.85…0.95 продолжаются на прямой дороге соседней
        // клетки с зазором 0.10 через границу.
        AddDashes(asphalt, horizontal: false, 0.5, 0.65, 0.95);

        return doc;
    }

    /// <summary>Перекрёсток на плите: две сквозные полосы с разметкой.</summary>
    public static TileDocument CreateRoadCross()
    {
        var doc = new TileDocument { Name = "Перекрёсток на плите", Background = "#F2EFE9" };
        AddPlate(doc);

        var asphalt = AddLayer(doc, "Асфальт", 0.12);
        asphalt.Shapes.Add(Poly("Асфальт", AsphaltFill, AsphaltFill,
            new(0.3, 0), new(0.7, 0), new(0.7, 0.3), new(1, 0.3),
            new(1, 0.7), new(0.7, 0.7), new(0.7, 1), new(0.3, 1),
            new(0.3, 0.7), new(0, 0.7), new(0, 0.3), new(0.3, 0.3)));
        // Только открытые кромки (уголки кварталов): торцы лучей на границе
        // клетки не обводятся, чтобы асфальт соседних тайлов сливался.
        asphalt.Shapes.Add(Line("Бордюр правый верхний", PlateEdge, 2, new(0.7, 0.3), new(0.7, 0)));
        asphalt.Shapes.Add(Line("Бордюр правый нижний", PlateEdge, 2, new(0.7, 1), new(0.7, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр верхний правый", PlateEdge, 2, new(0.7, 0.3), new(1, 0.3)));
        asphalt.Shapes.Add(Line("Бордюр нижний правый", PlateEdge, 2, new(1, 0.7), new(0.7, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр левый нижний", PlateEdge, 2, new(0.3, 0.7), new(0, 0.7)));
        asphalt.Shapes.Add(Line("Бордюр левый верхний", PlateEdge, 2, new(0, 0.3), new(0.3, 0.3)));
        asphalt.Shapes.Add(Line("Бордюр верхний левый", PlateEdge, 2, new(0.3, 0.3), new(0.3, 0)));
        asphalt.Shapes.Add(Line("Бордюр нижний левый", PlateEdge, 2, new(0.3, 1), new(0.3, 0.7)));
        AddDashes(asphalt, horizontal: true, 0.5);
        AddDashes(asphalt, horizontal: false, 0.5);

        return doc;
    }

    // ===== Вода =====

    /// <summary>Бассейн в центре плиты: каменный борт и голубая вода.</summary>
    public static TileDocument CreatePool()
    {
        var doc = new TileDocument { Name = "Бассейн", Background = "#F2EFE9" };
        AddPlate(doc);
        AddPool(doc, "Бассейн", new GridPoint(0.18, 0.18), new GridPoint(0.82, 0.82));
        return doc;
    }

    /// <summary>Бассейн у заднего края плиты.</summary>
    public static TileDocument CreatePoolEdge()
    {
        var doc = new TileDocument { Name = "Бассейн у края", Background = "#F2EFE9" };
        AddPlate(doc);
        AddPool(doc, "Бассейн", new GridPoint(0.06, 0.08), new GridPoint(0.94, 0.52));
        return doc;
    }

    /// <summary>Бассейн в углу плиты (как на референсе).</summary>
    public static TileDocument CreatePoolCorner()
    {
        var doc = new TileDocument { Name = "Бассейн в углу", Background = "#F2EFE9" };
        AddPlate(doc);
        AddPool(doc, "Бассейн", new GridPoint(0.04, 0.04), new GridPoint(0.58, 0.58));
        return doc;
    }

    // ===== Парк =====

    /// <summary>Ровный газон на плите.</summary>
    public static TileDocument CreateLawn()
    {
        var doc = new TileDocument { Name = "Газон", Background = "#F2EFE9" };
        AddPlate(doc);
        AddGrass(doc);
        return doc;
    }

    /// <summary>Газон с живой изгородью вдоль заднего края.</summary>
    public static TileDocument CreateHedge()
    {
        var doc = new TileDocument { Name = "Газон с изгородью", Background = "#F2EFE9" };
        AddPlate(doc);
        AddGrass(doc);

        var hedge = AddLayer(doc, "Изгородь", 0.12);
        hedge.Shapes.Add(Box("Изгородь", 0.06, 0.06, 0.88, 0.10, 0.12, HedgeFill, HedgeStroke));

        return doc;
    }

    /// <summary>Газон с Г-образной изгородью в углу.</summary>
    public static TileDocument CreateHedgeCorner()
    {
        var doc = new TileDocument { Name = "Уголок с изгородью", Background = "#F2EFE9" };
        AddPlate(doc);
        AddGrass(doc);

        var hedge = AddLayer(doc, "Изгородь", 0.12);
        hedge.Shapes.Add(Box("Изгородь вдоль X", 0.06, 0.06, 0.88, 0.10, 0.12, HedgeFill, HedgeStroke));
        hedge.Shapes.Add(Box("Изгородь вдоль Y", 0.06, 0.16, 0.10, 0.78, 0.12, HedgeFill, HedgeStroke));

        return doc;
    }

    /// <summary>Три куста на газоне: тёмные основания и светлые верхушки.</summary>
    public static TileDocument CreateBushes()
    {
        var doc = new TileDocument { Name = "Кустарник", Background = "#F2EFE9" };
        AddPlate(doc);
        AddGrass(doc);

        var bases = AddLayer(doc, "Кусты", 0.12);
        bases.Shapes.Add(Bush("Куст левый", 0.28, 0.34, 0.15, "#5E9B3A", "#3F7326"));
        bases.Shapes.Add(Bush("Куст правый", 0.64, 0.30, 0.14, "#5E9B3A", "#3F7326"));
        bases.Shapes.Add(Bush("Куст передний", 0.50, 0.64, 0.16, "#5E9B3A", "#3F7326"));

        var tops = AddLayer(doc, "Верхушки кустов", 0.22);
        tops.Shapes.Add(Bush("Верхушка левая", 0.27, 0.33, 0.10, "#79B84A", "#4C8A2F"));
        tops.Shapes.Add(Bush("Верхушка правая", 0.63, 0.29, 0.09, "#79B84A", "#4C8A2F"));
        tops.Shapes.Add(Bush("Верхушка передняя", 0.49, 0.63, 0.11, "#79B84A", "#4C8A2F"));

        return doc;
    }

    // ===== Здания =====

    /// <summary>Городской дом с бассейном на свободной части плиты.</summary>
    public static TileDocument CreateCityBuildingWithPool()
    {
        var doc = new TileDocument { Name = "Городской дом с бассейном", Background = "#F2EFE9" };
        AddPlate(doc);
        AddCityShell(doc, 0.06, 0.06, 0.54, 0.40);
        AddPool(doc, "Бассейн", new GridPoint(0.66, 0.66), new GridPoint(0.96, 0.96));
        return doc;
    }

    /// <summary>Городской дом с зелёным навесом над входом.</summary>
    public static TileDocument CreateCityBuildingWithAwning()
    {
        var doc = new TileDocument { Name = "Городской дом с навесом", Background = "#F2EFE9" };
        AddPlate(doc);
        AddCityShell(doc, 0.16, 0.16, 0.66, 0.40);

        var awning = AddLayer(doc, "Навес", 0.38);
        awning.Shapes.Add(Box("Навес", 0.14, 0.82, 0.70, 0.14, 0.04, HedgeFill, HedgeStroke));

        return doc;
    }

    /// <summary>Городской дом с шатровой крышей-пирамидой.</summary>
    public static TileDocument CreateCityBuildingWithTower()
    {
        var doc = new TileDocument { Name = "Городской дом с шатром", Background = "#F2EFE9" };
        AddPlate(doc);
        var roofTop = AddCityShell(doc, 0.16, 0.16, 0.66, 0.38);

        var tower = AddLayer(doc, "Шатёр", roofTop);
        tower.Shapes.Add(new PyramidShape
        {
            Name = "Шатёр",
            Origin = new GridPoint(0.14, 0.14),
            Width = 0.72,
            Depth = 0.72,
            Height = 0.38,
            Fill = PlateFill,
            Stroke = PlateStroke,
            StrokeThickness = 1
        });

        return doc;
    }

    /// <summary>Городской дом с колоннадой и синим навесом-портиком.</summary>
    public static TileDocument CreateCityBuildingWithColumns()
    {
        var doc = new TileDocument { Name = "Городской дом с колоннадой", Background = "#F2EFE9" };
        AddPlate(doc);
        AddCityShell(doc, 0.14, 0.14, 0.52, 0.36);

        var columns = AddLayer(doc, "Колонны", 0.12);
        foreach (var x in new[] { 0.18, 0.32, 0.46 })
        {
            columns.Shapes.Add(Box($"Колонна {x:0.00}", x, 0.70, 0.05, 0.06, 0.30, PlateFill, PlateStroke));
        }

        var canopy = AddLayer(doc, "Портик", 0.42);
        canopy.Shapes.Add(Box("Портик", 0.12, 0.66, 0.56, 0.18, 0.05, "#7FA7C9", "#4A6B8A"));

        return doc;
    }

    // ===== Мелочи =====

    /// <summary>Деревянный забор буквой Г: столбы и две перекладины.</summary>
    public static TileDocument CreateFence()
    {
        var doc = new TileDocument { Name = "Забор", Background = "#F2EFE9" };
        AddPlate(doc);

        var posts = AddLayer(doc, "Столбы", 0.12);
        for (var i = 0; i < 5; i++)
        {
            var x = 0.10 + i * 0.20;
            posts.Shapes.Add(Box($"Столб X {i + 1}", x, 0.10, 0.05, 0.05, 0.20, WoodFill, WoodStroke));
        }
        for (var i = 0; i < 3; i++)
        {
            var y = 0.35 + i * 0.20;
            posts.Shapes.Add(Box($"Столб Y {i + 1}", 0.10, y, 0.05, 0.05, 0.20, WoodFill, WoodStroke));
        }

        var railLow = AddLayer(doc, "Нижние перекладины", 0.20);
        railLow.Shapes.Add(Line("Перекладина X", WoodStroke, 2, new(0.10, 0.125), new(0.90, 0.125)));
        railLow.Shapes.Add(Line("Перекладина Y", WoodStroke, 2, new(0.125, 0.10), new(0.125, 0.90)));

        var railHigh = AddLayer(doc, "Верхние перекладины", 0.27);
        railHigh.Shapes.Add(Line("Перекладина X", WoodStroke, 2, new(0.10, 0.125), new(0.90, 0.125)));
        railHigh.Shapes.Add(Line("Перекладина Y", WoodStroke, 2, new(0.125, 0.10), new(0.125, 0.90)));

        return doc;
    }

    /// <summary>Каменная арка с зелёной крышей.</summary>
    public static TileDocument CreateArch()
    {
        var doc = new TileDocument { Name = "Арка", Background = "#F2EFE9" };
        AddPlate(doc);

        var stone = AddLayer(doc, "Опора", 0.12);
        stone.Shapes.Add(Box("Левая опора", 0.14, 0.44, 0.10, 0.10, 0.30, PlateFill, PlateStroke));
        stone.Shapes.Add(Box("Правая опора", 0.76, 0.44, 0.10, 0.10, 0.30, PlateFill, PlateStroke));
        stone.Shapes.Add(Box("Перекрытие", 0.14, 0.44, 0.72, 0.10, 0.08, PlateFill, PlateStroke));

        var crown = AddLayer(doc, "Зелёная крыша", 0.50);
        crown.Shapes.Add(Box("Крыша", 0.12, 0.43, 0.76, 0.12, 0.05, HedgeFill, HedgeStroke));

        return doc;
    }

    /// <summary>Две солнечные панели в деревянной раме на плите.</summary>
    public static TileDocument CreateSolarPanels()
    {
        var doc = new TileDocument { Name = "Солнечные панели", Background = "#F2EFE9" };
        AddPlate(doc);

        var panels = AddLayer(doc, "Панели", 0.12);
        panels.Shapes.Add(Box("Панель левая", 0.10, 0.16, 0.34, 0.34, 0.05, PanelFill, PanelStroke));
        panels.Shapes.Add(Box("Панель правая", 0.56, 0.46, 0.34, 0.34, 0.05, PanelFill, PanelStroke));

        var frames = AddLayer(doc, "Рамы", 0.18);
        frames.Shapes.Add(Line("Рама левая", WoodStroke, 2,
            new(0.10, 0.16), new(0.44, 0.16), new(0.44, 0.50), new(0.10, 0.50), new(0.10, 0.16)));
        frames.Shapes.Add(Line("Рама правая", WoodStroke, 2,
            new(0.56, 0.46), new(0.90, 0.46), new(0.90, 0.80), new(0.56, 0.80), new(0.56, 0.46)));
        frames.Shapes.Add(Line("Соты левая 1", WoodStroke, 1.5, new(0.27, 0.16), new(0.27, 0.50)));
        frames.Shapes.Add(Line("Соты левая 2", WoodStroke, 1.5, new(0.10, 0.33), new(0.44, 0.33)));
        frames.Shapes.Add(Line("Соты правая 1", WoodStroke, 1.5, new(0.73, 0.46), new(0.73, 0.80)));
        frames.Shapes.Add(Line("Соты правая 2", WoodStroke, 1.5, new(0.56, 0.63), new(0.90, 0.63)));

        return doc;
    }

    // ===== Общие строительные блоки =====

    private static void AddPlate(TileDocument doc)
    {
        var layer = new Layer("Плита", 0);
        layer.Shapes.Add(Box("Плита", 0, 0, 1, 1, 0.12, PlateFill, PlateStroke));
        doc.Layers.Add(layer);
    }

    private static Layer AddLayer(TileDocument doc, string name, double elevation)
    {
        var layer = new Layer(name, elevation);

        // держим список слоёв «пирогом»: по возрастанию высоты
        var index = doc.Layers.FindIndex(x => x.Elevation > elevation);
        if (index < 0) doc.Layers.Add(layer);
        else doc.Layers.Insert(index, layer);

        return layer;
    }

    private static void AddPool(TileDocument doc, string name, GridPoint from, GridPoint to)
    {
        const double rim = 0.05;
        var layer = AddLayer(doc, name, 0.12);

        layer.Shapes.Add(Poly($"Борт {name}", PlateFill, PlateStroke,
            from, new(to.X, from.Y), to, new(from.X, to.Y)));
        layer.Shapes.Add(Poly($"Вода {name}", WaterFill, WaterStroke,
            new(from.X + rim, from.Y + rim),
            new(to.X - rim, from.Y + rim),
            new(to.X - rim, to.Y - rim),
            new(from.X + rim, to.Y - rim)));
        layer.Shapes.Add(Line($"Блик {name}", WaterGlint, 1.5,
            new(from.X + rim * 2, from.Y + rim * 2),
            new((from.X + to.X) / 2, from.Y + rim * 2)));
    }

    private static void AddGrass(TileDocument doc)
    {
        var layer = AddLayer(doc, "Газон", 0.12);
        layer.Shapes.Add(Poly("Газон", GrassFill, GrassStroke,
            new(0.06, 0.06), new(0.94, 0.06), new(0.94, 0.94), new(0.06, 0.94)));
    }

    /// <summary>
    /// Корпус городского дома: красные стены, дверь и окна на передней стене,
    /// бежевая плита-крыша со свесом. Возвращает высоту верха крыши.
    /// </summary>
    private static double AddCityShell(
        TileDocument doc, double x0, double y0, double size, double wallHeight)
    {
        var walls = AddLayer(doc, "Стены", 0.12);
        walls.Shapes.Add(Box("Стены", x0, y0, size, size, wallHeight, WallFill, WallStroke));

        var decor = AddLayer(doc, "Окна и дверь", 0.121);
        var y1 = y0 + size;
        var centerX = x0 + size / 2;

        decor.Shapes.Add(Wall("Дверь", centerX - 0.05, y1, centerX + 0.05, y1,
            baseHeight: 0.02, height: 0.24, DoorFill, DoorStroke));
        decor.Shapes.Add(Wall("Окно левое", x0 + 0.06, y1, x0 + 0.16, y1,
            baseHeight: 0.12, height: 0.14, WindowFill, WindowStroke));
        decor.Shapes.Add(Wall("Окно правое", x0 + size - 0.16, y1, x0 + size - 0.06, y1,
            baseHeight: 0.12, height: 0.14, WindowFill, WindowStroke));

        var roof = AddLayer(doc, "Крыша", 0.12 + wallHeight);
        roof.Shapes.Add(Box("Крыша", x0 - 0.03, y0 - 0.03, size + 0.06, size + 0.06, 0.10, RoofFill, PlateStroke));

        return 0.12 + wallHeight + 0.10;
    }

    private static void AddDashes(
        Layer layer, bool horizontal, double fixedCoordinate, double from = 0.05, double to = 0.95)
    {
        // Штрих 0.10 и промежуток 0.10; у краёв клетки остаётся 0.05 —
        // на стыке двух тайлов суммарный промежуток тоже 0.10, пунктир непрерывен.
        const double dash = 0.10;
        const double step = 0.20;
        for (var start = from; start + dash <= to + 1e-9; start += step)
        {
            var end = start + dash;
            layer.Shapes.Add(horizontal
                ? Line("Разметка", "#FFFFFF", 2, new(start, fixedCoordinate), new(end, fixedCoordinate))
                : Line("Разметка", "#FFFFFF", 2, new(fixedCoordinate, start), new(fixedCoordinate, end)));
        }
    }

    private static BoxShape Box(
        string name, double x, double y, double width, double depth, double height,
        string fill, string stroke) => new()
    {
        Name = name,
        Origin = new GridPoint(x, y),
        Width = width,
        Depth = depth,
        Height = height,
        Fill = fill,
        Stroke = stroke,
        StrokeThickness = 1
    };

    private static PolygonShape Poly(string name, string fill, string stroke, params GridPoint[] points) => new()
    {
        Name = name,
        Fill = fill,
        Stroke = stroke,
        StrokeThickness = 1,
        Points = [.. points]
    };

    private static LineShape Line(
        string name, string stroke, double thickness, params GridPoint[] points) => new()
    {
        Name = name,
        Fill = "none",
        Stroke = stroke,
        StrokeThickness = thickness,
        Points = [.. points]
    };

    private static WallShape Wall(
        string name, double ax, double ay, double bx, double by,
        double baseHeight, double height, string fill, string stroke) => new()
    {
        Name = name,
        A = new GridPoint(ax, ay),
        B = new GridPoint(bx, by),
        Base = baseHeight,
        Height = height,
        Fill = fill,
        Stroke = stroke,
        StrokeThickness = 1
    };

    private static EllipseShape Bush(
        string name, double x, double y, double radius, string fill, string stroke) => new()
    {
        Name = name,
        Center = new GridPoint(x, y),
        RadiusX = radius,
        RadiusY = radius,
        Fill = fill,
        Stroke = stroke,
        StrokeThickness = 1
    };
}
