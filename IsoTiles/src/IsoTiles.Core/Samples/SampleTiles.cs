using IsoTiles.Core.Models;

namespace IsoTiles.Core.Samples;

/// <summary>
/// Встроенные примеры тайлов: используются CLI (команда example),
/// кнопкой «Пример» в GUI и демо-ноутбуком.
/// </summary>
public static partial class SampleTiles
{
    /// <summary>Изометрический домик из четырёх слоёв «пирога».</summary>
    public static TileDocument CreateHouse()
    {
        var doc = new TileDocument { Name = "Домик", Background = "#F2EFE9" };

        // 1. Основание — газон
        var baseLayer = new Layer("Газон", 0);
        baseLayer.Shapes.Add(new PolygonShape
        {
            Name = "Газон",
            Fill = "#8BC34A",
            Stroke = "#689F38",
            StrokeThickness = 1,
            Points = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)]
        });
        doc.Layers.Add(baseLayer);

        // 2. Стены — куб
        var wallsLayer = new Layer("Стены", 0);
        wallsLayer.Shapes.Add(new BoxShape
        {
            Name = "Стены",
            Origin = new GridPoint(0.2, 0.2),
            Width = 0.6,
            Depth = 0.6,
            Height = 0.45,
            Fill = "#E0B089",
            Stroke = "#8D6E63",
            StrokeThickness = 1
        });
        doc.Layers.Add(wallsLayer);

        // 3. Крыльцо — коврик перед дверью
        var porchLayer = new Layer("Крыльцо", 0.01);
        porchLayer.Shapes.Add(new PolygonShape
        {
            Name = "Коврик",
            Fill = "#795548",
            Stroke = "#5D4037",
            StrokeThickness = 1,
            Points = [new(0.32, 0.8), new(0.68, 0.8), new(0.68, 0.95), new(0.32, 0.95)]
        });
        doc.Layers.Add(porchLayer);

        // 4. Крыша — красный «куб» поверх стен
        var roofLayer = new Layer("Крыша", 0.45);
        roofLayer.Shapes.Add(new BoxShape
        {
            Name = "Крыша",
            Origin = new GridPoint(0.15, 0.15),
            Width = 0.7,
            Depth = 0.7,
            Height = 0.2,
            Fill = "#C62828",
            Stroke = "#8E0000",
            StrokeThickness = 1
        });
        doc.Layers.Add(roofLayer);

        return doc;
    }

    /// <summary>Дорожный тайл: перекрёсток с разметкой.</summary>
    public static TileDocument CreateRoad()
    {
        var doc = new TileDocument { Name = "Перекрёсток", Background = "#9CCC65" };

        var asphalt = new Layer("Асфальт", 0);
        asphalt.Shapes.Add(new PolygonShape
        {
            Name = "Асфальт",
            Fill = "#616161",
            Stroke = "#424242",
            StrokeThickness = 1,
            Points = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)]
        });
        asphalt.Shapes.Add(new LineShape
        {
            Name = "Разметка горизонталь",
            Fill = "none",
            Stroke = "#FFFFFF",
            StrokeThickness = 2,
            Points = [new(0, 0.5), new(1, 0.5)]
        });
        asphalt.Shapes.Add(new LineShape
        {
            Name = "Разметка вертикаль",
            Fill = "none",
            Stroke = "#FFFFFF",
            StrokeThickness = 2,
            Points = [new(0.5, 0), new(0.5, 1)]
        });
        doc.Layers.Add(asphalt);

        var curb = new Layer("Бордюр", 0.04);
        curb.Shapes.Add(new LineShape
        {
            Name = "Бордюр",
            Stroke = "#BDBDBD",
            StrokeThickness = 3,
            Points = [new(0.05, 0.05), new(0.95, 0.05), new(0.95, 0.95), new(0.05, 0.95), new(0.05, 0.05)]
        });
        doc.Layers.Add(curb);

        return doc;
    }

    /// <summary>Тайл «Дерево»: ствол-куб и крона из двух эллипсов на разных высотах.</summary>
    public static TileDocument CreateTree()
    {
        var doc = new TileDocument { Name = "Дерево", Background = "#F2EFE9" };

        var ground = new Layer("Трава", 0);
        ground.Shapes.Add(new PolygonShape
        {
            Name = "Трава",
            Fill = "#8BC34A",
            Stroke = "#689F38",
            StrokeThickness = 1,
            Points = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)]
        });
        doc.Layers.Add(ground);

        var trunk = new Layer("Ствол", 0);
        trunk.Shapes.Add(new BoxShape
        {
            Name = "Ствол",
            Origin = new GridPoint(0.42, 0.42),
            Width = 0.16,
            Depth = 0.16,
            Height = 0.35,
            Fill = "#8D6E63",
            Stroke = "#5D4037",
            StrokeThickness = 1
        });
        doc.Layers.Add(trunk);

        var crown = new Layer("Крона", 0.35);
        crown.Shapes.Add(new EllipseShape
        {
            Name = "Крона нижняя",
            Fill = "#66BB6A",
            Stroke = "#2E7D32",
            StrokeThickness = 1,
            Center = new GridPoint(0.5, 0.5),
            RadiusX = 0.3,
            RadiusY = 0.3
        });
        doc.Layers.Add(crown);

        var crownTop = new Layer("Крона верхняя", 0.55);
        crownTop.Shapes.Add(new EllipseShape
        {
            Name = "Крона верхняя",
            Fill = "#81C784",
            Stroke = "#2E7D32",
            StrokeThickness = 1,
            Center = new GridPoint(0.45, 0.45),
            RadiusX = 0.22,
            RadiusY = 0.22
        });
        doc.Layers.Add(crownTop);

        return doc;
    }

    /// <summary>
    /// Тайл «Фонтан» из референса: постамент, голубая вода,
    /// серая колонна и шпиль-пирамида.
    /// </summary>
    public static TileDocument CreateFountain()
    {
        var doc = new TileDocument { Name = "Фонтан", Background = "#F2EFE9" };

        var pedestal = new Layer("Постамент", 0);
        pedestal.Shapes.Add(new BoxShape
        {
            Name = "Постамент",
            Origin = new GridPoint(0, 0),
            Width = 1,
            Depth = 1,
            Height = 0.12,
            Fill = "#E8E0CE",
            Stroke = "#B09B6E",
            StrokeThickness = 1
        });
        doc.Layers.Add(pedestal);

        var water = new Layer("Вода", 0.12);
        water.Shapes.Add(new PolygonShape
        {
            Name = "Вода",
            Fill = "#64B5F6",
            Stroke = "#1E88E5",
            StrokeThickness = 1,
            Points = [new(0.1, 0.1), new(0.9, 0.1), new(0.9, 0.9), new(0.1, 0.9)]
        });
        doc.Layers.Add(water);

        var column = new Layer("Колонна", 0.12);
        column.Shapes.Add(new BoxShape
        {
            Name = "Колонна",
            Origin = new GridPoint(0.42, 0.42),
            Width = 0.16,
            Depth = 0.16,
            Height = 0.22,
            Fill = "#90A4AE",
            Stroke = "#546E7A",
            StrokeThickness = 1
        });
        doc.Layers.Add(column);

        var spire = new Layer("Шпиль", 0.34);
        spire.Shapes.Add(new PyramidShape
        {
            Name = "Шпиль",
            Origin = new GridPoint(0.36, 0.36),
            Width = 0.28,
            Depth = 0.28,
            Height = 0.3,
            Fill = "#B0BEC5",
            Stroke = "#546E7A",
            StrokeThickness = 1
        });
        doc.Layers.Add(spire);

        return doc;
    }

    /// <summary>
    /// Тайл «Поворот дороги»: бежевая плита и асфальтовая дуга-поворот.
    /// Прямые, Т-образные и перекрёстки собираются полигонами на той же плите.
    /// </summary>
    public static TileDocument CreateRoadTurn()
    {
        var doc = new TileDocument { Name = "Поворот дороги", Background = "#F2EFE9" };

        var plate = new Layer("Плита", 0);
        plate.Shapes.Add(new BoxShape
        {
            Name = "Плита",
            Origin = new GridPoint(0, 0),
            Width = 1,
            Depth = 1,
            Height = 0.12,
            Fill = "#E8E0CE",
            Stroke = "#B09B6E",
            StrokeThickness = 1
        });
        doc.Layers.Add(plate);

        var asphalt = new Layer("Асфальт", 0.12);
        // Кольцо поворота той же ширины, что и прямая/перекрёстки: полоса 0.3…0.7.
        // На кромке x=0 (угол 90°) дуга занимает y 0.3…0.7 — стыкуется с прямой
        // вдоль X; на кромке y=0 (угол 0°) — x 0.3…0.7, стыкуется с прямой вдоль Y.
        // Заливка и обводка одним цветом: на стыке клеток дуга сливается с соседней
        // дорогой без тёмного радиального шва.
        asphalt.Shapes.Add(new ArcShape
        {
            Name = "Поворот",
            Center = new GridPoint(0, 0),
            OuterRadius = 0.7,
            InnerRadius = 0.3,
            StartAngleDeg = 0,
            SweepAngleDeg = 90,
            Fill = "#4D4D4D",
            Stroke = "#4D4D4D",
            StrokeThickness = 1
        });

        // Бордюры вдоль внешней и внутренней кромок дуги — такие же светлые,
        // как у прямой, Т-образного и крестового тайлов; на границе клетки
        // они точно встречаются с бордюрами соседнего тайла.
        const double curbOuterRadius = 0.7;
        const double curbInnerRadius = 0.3;
        const int curbSegments = 32;

        GridPoint ArcPoint(double radius, double angleDeg)
        {
            var radians = angleDeg * Math.PI / 180;
            return new GridPoint(radius * Math.Cos(radians), radius * Math.Sin(radians));
        }

        foreach (var (name, radius) in new[]
        {
            ("Бордюр внешний", curbOuterRadius),
            ("Бордюр внутренний", curbInnerRadius)
        })
        {
            var points = new List<GridPoint>(curbSegments + 1);
            for (var i = 0; i <= curbSegments; i++)
                points.Add(ArcPoint(radius, 90.0 * i / curbSegments));

            asphalt.Shapes.Add(new LineShape
            {
                Name = name,
                Fill = "none",
                Stroke = PlateEdge,
                StrokeThickness = 2,
                Points = points
            });
        }

        // Пунктирная осевая разметка вдоль дуги (радиус 0.5) с тем же шагом
        // 0.10 штрих / 0.10 промежуток в единицах длины дуги, что и у прямой.
        // У границ клетки оставлен зазор 0.05, поэтому через стык с соседним
        // тайлом получается такой же промежуток 0.10, как внутри тайла.
        const double markingRadius = 0.5;
        const double dashLength = 0.10;
        const double edgeGap = 0.05;
        const int dashCount = 4;
        var arcLength = markingRadius * Math.PI / 2;
        var innerGap = (arcLength - 2 * edgeGap - dashCount * dashLength) / (dashCount - 1);

        for (var i = 0; i < dashCount; i++)
        {
            var s0 = edgeGap + i * (dashLength + innerGap);
            var s1 = s0 + dashLength;
            asphalt.Shapes.Add(new LineShape
            {
                Name = "Разметка поворота",
                Fill = "none",
                Stroke = "#FFFFFF",
                StrokeThickness = 2,
                Points =
                [
                    ArcPoint(markingRadius, s0 / markingRadius * 180 / Math.PI),
                    ArcPoint(markingRadius, s1 / markingRadius * 180 / Math.PI)
                ]
            });
        }

        doc.Layers.Add(asphalt);

        return doc;
    }

    /// <summary>
    /// Тайл «Городской дом» в стиле референса: бежевый постамент-плита,
    /// красные стены-куб и бежевая плита-крыша со свесом.
    /// </summary>
    public static TileDocument CreateCityBuilding()
    {
        var doc = new TileDocument { Name = "Городской дом", Background = "#F2EFE9" };

        // 1. Постамент — плита на всю клетку (как у всех тайлов набора)
        var pedestal = new Layer("Постамент", 0);
        pedestal.Shapes.Add(new BoxShape
        {
            Name = "Постамент",
            Origin = new GridPoint(0, 0),
            Width = 1,
            Depth = 1,
            Height = 0.12,
            Fill = "#E8E0CE",
            Stroke = "#B09B6E",
            StrokeThickness = 1
        });
        doc.Layers.Add(pedestal);

        // 2. Красные стены
        var walls = new Layer("Стены", 0.12);
        walls.Shapes.Add(new BoxShape
        {
            Name = "Стены",
            Origin = new GridPoint(0.22, 0.22),
            Width = 0.56,
            Depth = 0.56,
            Height = 0.4,
            Fill = "#B04A4A",
            Stroke = "#7A2626",
            StrokeThickness = 1
        });
        doc.Layers.Add(walls);

        // 3. Окна и дверь на передней стене (вертикальные прямоугольники)
        var decor = new Layer("Окна и дверь", 0.12);
        decor.Shapes.Add(new WallShape
        {
            Name = "Дверь",
            A = new GridPoint(0.44, 0.78),
            B = new GridPoint(0.56, 0.78),
            Base = 0,
            Height = 0.26,
            Fill = "#5D4037",
            Stroke = "#3E2723",
            StrokeThickness = 1
        });
        decor.Shapes.Add(new WallShape
        {
            Name = "Окно левое",
            A = new GridPoint(0.28, 0.78),
            B = new GridPoint(0.4, 0.78),
            Base = 0.14,
            Height = 0.16,
            Fill = "#7FA7C9",
            Stroke = "#4A6B8A",
            StrokeThickness = 1
        });
        decor.Shapes.Add(new WallShape
        {
            Name = "Окно правое",
            A = new GridPoint(0.6, 0.78),
            B = new GridPoint(0.72, 0.78),
            Base = 0.14,
            Height = 0.16,
            Fill = "#7FA7C9",
            Stroke = "#4A6B8A",
            StrokeThickness = 1
        });
        doc.Layers.Add(decor);

        // 4. Плита-крыша со свесом
        var roof = new Layer("Крыша", 0.52);
        roof.Shapes.Add(new BoxShape
        {
            Name = "Крыша",
            Origin = new GridPoint(0.17, 0.17),
            Width = 0.66,
            Depth = 0.66,
            Height = 0.1,
            Fill = "#E8E0CE",
            Stroke = "#B09B6E",
            StrokeThickness = 1
        });
        doc.Layers.Add(roof);

        return doc;
    }
}
