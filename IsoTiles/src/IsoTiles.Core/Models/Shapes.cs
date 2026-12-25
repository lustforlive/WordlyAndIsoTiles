namespace IsoTiles.Core.Models;

/// <summary>
/// Точка в координатах сетки тайла. Тайл имеет размер 1x1,
/// поэтому x и y обычно лежат в диапазоне [0..1].
/// </summary>
public readonly record struct GridPoint(double X, double Y)
{
    public static GridPoint Center => new(0.5, 0.5);
}

/// <summary>Точка в экранных координатах (пиксели).</summary>
public readonly record struct ScreenPoint(double X, double Y);

/// <summary>
/// Базовый класс векторного примитива тайла.
/// Все координаты хранятся в системе сетки тайла (1x1),
/// поэтому модель не зависит ни от экрана, ни от графической библиотеки.
/// Цвета — строки вида "#RRGGBB" или "#AARRGGBB".
/// </summary>
public abstract class ShapeBase
{
    /// <summary>Имя примитива (для списка в редакторе).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Цвет заливки (#RRGGBB, #AARRGGBB или "none").</summary>
    public string Fill { get; set; } = "#808080";

    /// <summary>Цвет контура.</summary>
    public string Stroke { get; set; } = "#303030";

    /// <summary>Толщина контура в экранных пикселях при масштабе 1.</summary>
    public double StrokeThickness { get; set; } = 1.0;

    /// <summary>Человекочитаемое название типа примитива.</summary>
    public abstract string Kind { get; }
}

/// <summary>Многоугольник (замкнутая ломаная с заливкой).</summary>
public sealed class PolygonShape : ShapeBase
{
    public List<GridPoint> Points { get; set; } = new();

    public override string Kind => "Polygon";
}

/// <summary>Ломаная линия (не замкнута, без заливки).</summary>
public sealed class LineShape : ShapeBase
{
    public List<GridPoint> Points { get; set; } = new();

    public override string Kind => "Line";
}

/// <summary>Эллипс, лежащий на верхней плоскости слоя.</summary>
public sealed class EllipseShape : ShapeBase
{
    public GridPoint Center { get; set; } = GridPoint.Center;

    public double RadiusX { get; set; } = 0.2;

    public double RadiusY { get; set; } = 0.2;

    public override string Kind => "Ellipse";
}

/// <summary>
/// Изометрический «куб»: прямоугольный участок слоя (основание)
/// с высотой Height в единицах сетки. Рендерится тремя гранями:
/// верхняя плоскость и две видимые боковые.
/// Самый быстрый способ собирать объёмные тайлы.
/// </summary>
public sealed class BoxShape : ShapeBase
{
    /// <summary>Левый верхний угол основания в координатах сетки.</summary>
    public GridPoint Origin { get; set; } = new(0.25, 0.25);

    public double Width { get; set; } = 0.5;

    public double Depth { get; set; } = 0.5;

    /// <summary>Высота блока в единицах сетки (сколько «пирога» он добавляет).</summary>
    public double Height { get; set; } = 0.5;

    public override string Kind => "Box";
}

/// <summary>
/// Пирамида: прямоугольное основание + высота, вершина в центре основания
/// (как шпиль фонтана или крыша-шатёр из референса).
/// Рендерится двумя видимыми гранями с разным затенением.
/// </summary>
public sealed class PyramidShape : ShapeBase
{
    /// <summary>Левый верхний угол основания в координатах сетки.</summary>
    public GridPoint Origin { get; set; } = new(0.3, 0.3);

    public double Width { get; set; } = 0.4;

    public double Depth { get; set; } = 0.4;

    /// <summary>Высота вершины над слоем в единицах сетки.</summary>
    public double Height { get; set; } = 0.5;

    public override string Kind => "Pyramid";
}

/// <summary>
/// Вертикальный прямоугольник на стене: опирается на отрезок A–B (линия стены
/// на земле) и поднимается от отметки Base на Height вверх.
/// Так делаются окна, двери, витрины и вывески из референса.
/// </summary>
public sealed class WallShape : ShapeBase
{
    /// <summary>Начало линии стены (на земле).</summary>
    public GridPoint A { get; set; } = new(0.3, 0.8);

    /// <summary>Конец линии стены (на земле).</summary>
    public GridPoint B { get; set; } = new(0.5, 0.8);

    /// <summary>Отметка низа прямоугольника над слоем.</summary>
    public double Base { get; set; }

    /// <summary>Высота прямоугольника вверх от Base.</summary>
    public double Height { get; set; } = 0.25;

    public override string Kind => "Wall";
}

/// <summary>
/// Дуга — кольцевой сектор в плоскости слоя (в единицах сетки).
/// Закрывает криволинейные дороги-повороты из референса:
/// центр в углу клетки, радиусы внешний/внутренний, углы в градусах.
/// </summary>
public sealed class ArcShape : ShapeBase
{
    /// <summary>Центр дуги (в координатах сетки).</summary>
    public GridPoint Center { get; set; } = new(0, 0);

    /// <summary>Внешний радиус.</summary>
    public double OuterRadius { get; set; } = 0.8;

    /// <summary>Внутренний радиус.</summary>
    public double InnerRadius { get; set; } = 0.3;

    /// <summary>Начальный угол в градусах (0 = +X, против часовой).</summary>
    public double StartAngleDeg { get; set; }

    /// <summary>Угол дуги в градусах (положительный — против часовой).</summary>
    public double SweepAngleDeg { get; set; } = 90;

    public override string Kind => "Arc";

    /// <summary>Полигональная аппроксимация дуги: внешняя кромка + внутренняя обратно.</summary>
    public List<GridPoint> BuildPoints(int segments = 32)
    {
        var points = new List<GridPoint>(segments * 2 + 2);
        var start = StartAngleDeg * Math.PI / 180;
        var sweep = SweepAngleDeg * Math.PI / 180;

        for (var i = 0; i <= segments; i++)
        {
            var angle = start + sweep * i / segments;
            points.Add(new GridPoint(
                Center.X + OuterRadius * Math.Cos(angle),
                Center.Y + OuterRadius * Math.Sin(angle)));
        }

        for (var i = segments; i >= 0; i--)
        {
            var angle = start + sweep * i / segments;
            points.Add(new GridPoint(
                Center.X + InnerRadius * Math.Cos(angle),
                Center.Y + InnerRadius * Math.Sin(angle)));
        }

        return points;
    }
}
