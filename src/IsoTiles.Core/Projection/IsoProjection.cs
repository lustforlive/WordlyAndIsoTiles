using IsoTiles.Core.Models;

namespace IsoTiles.Core.Projection;

/// <summary>
/// Изометрическая проекция 2:1 — классическая для игр.
/// Плоскость сетки 1x1 превращается в ромб шириной <see cref="UnitWidth"/> пикселей
/// и высотой вдвое меньше; координата z (высота) сдвигает точку вверх по экрану.
///
///   screenX = (x - y) * unitWidth / 2 + offsetX
///   screenY = (x + y) * unitWidth / 4 - z * unitWidth / 2 + offsetY
///
/// Поддерживается разворот ракурса на 90/180/270° вокруг центра тайла (0.5, 0.5)
/// или центра сцены, а также размещение тайла в сцене: локальный поворот клетки
/// и сдвиг на координаты клетки (GridX, GridY). Высота z при этом остаётся
/// вертикальной — здания не «заваливаются».
/// </summary>
public sealed class IsoProjection
{
    /// <summary>Ширина одной единицы сетки в пикселях (при масштабе 1).</summary>
    public double UnitWidth { get; }

    /// <summary>
    /// Разворот ракурса в четверть-оборотах: 0 — исходный вид, 1 — 90°,
    /// 2 — 180°, 3 — 270°. Хранится нормализованным в диапазоне 0..3.
    /// </summary>
    public int QuarterTurns { get; }

    /// <summary>Центр, вокруг которого разворачивается весь вид (тайл или сцена).</summary>
    public double RotationCenterX { get; }
    public double RotationCenterY { get; }

    /// <summary>Поворот тайла внутри его клетки при размещении в сцене (0..3 четверть-оборота).</summary>
    public int LocalQuarterTurns { get; }

    /// <summary>Сдвиг клетки тайла в сцене (в единицах сетки).</summary>
    public double GridOffsetX { get; }
    public double GridOffsetY { get; }

    /// <summary>
    /// Дополнительный сдвиг экранных координат, который центрирует сцену
    /// на холсте/картинке. Не влияет на сетку и обратную проекцию.
    /// </summary>
    public double ScreenOffsetX { get; }
    public double ScreenOffsetY { get; }

    /// <summary>Итоговый поворот относительно камеры: разворот вида + локальный поворот тайла.</summary>
    public int EffectiveQuarterTurns => NormalizeQuarterTurns(QuarterTurns + LocalQuarterTurns);

    public IsoProjection(double unitWidth = 64, int quarterTurns = 0,
        double rotationCenterX = 0.5, double rotationCenterY = 0.5,
        int localQuarterTurns = 0, double gridOffsetX = 0, double gridOffsetY = 0,
        double screenOffsetX = 0, double screenOffsetY = 0)
    {
        if (unitWidth <= 0) throw new ArgumentOutOfRangeException(nameof(unitWidth));
        UnitWidth = unitWidth;
        QuarterTurns = NormalizeQuarterTurns(quarterTurns);
        RotationCenterX = rotationCenterX;
        RotationCenterY = rotationCenterY;
        LocalQuarterTurns = NormalizeQuarterTurns(localQuarterTurns);
        GridOffsetX = gridOffsetX;
        GridOffsetY = gridOffsetY;
        ScreenOffsetX = screenOffsetX;
        ScreenOffsetY = screenOffsetY;
    }

    /// <summary>Переводит градусы (0/90/180/270) в четверть-обороты.</summary>
    public static int DegreesToQuarterTurns(int degrees) => NormalizeQuarterTurns(degrees / 90);

    /// <summary>
    /// Проекция для всего вида сцены (без локального сдвига конкретного тайла).
    /// Центр сцены приводится к той же точке холста, что и центр одиночного
    /// тайла при прежнем рендере (0; unitWidth/4) — поведение одиночного тайла
    /// при этом не меняется, а большая сцена не уезжает за кадр.
    /// </summary>
    public static IsoProjection ForSceneView(double unitWidth, int viewQuarterTurns,
        double centerX, double centerY)
    {
        var half = unitWidth / 2;
        var quarter = unitWidth / 4;
        var rawCenterX = (centerX - centerY) * half;
        var rawCenterY = (centerX + centerY) * quarter;
        return new IsoProjection(
            unitWidth,
            viewQuarterTurns,
            centerX,
            centerY,
            screenOffsetX: -rawCenterX,
            screenOffsetY: quarter - rawCenterY);
    }

    /// <summary>Проекция для конкретного экземпляра тайла в сцене.</summary>
    public static IsoProjection ForPlacement(double unitWidth, int viewQuarterTurns,
        double centerX, double centerY, TilePlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        var view = ForSceneView(unitWidth, viewQuarterTurns, centerX, centerY);
        return new IsoProjection(
            unitWidth,
            viewQuarterTurns,
            centerX,
            centerY,
            placement.QuarterTurns,
            placement.GridX,
            placement.GridY,
            view.ScreenOffsetX,
            view.ScreenOffsetY);
    }

    /// <summary>
    /// Грань куба/пирамиды при x = max видна камере при текущем ракурсе.
    /// При повороте на 90° видимой становится противоположная грань.
    /// </summary>
    public bool NearXIsMax => EffectiveQuarterTurns is 0 or 1;

    /// <summary>
    /// Грань при y = max видна камере при текущем ракурсе.
    /// </summary>
    public bool NearYIsMax => EffectiveQuarterTurns is 0 or 3;

    /// <summary>
    /// «Глубина» точки в повёрнутой системе координат: чем больше значение,
    /// тем ближе точка к зрителю. Помогает сортировать слои с одинаковой высотой.
    /// </summary>
    public double Depth(GridPoint p)
    {
        var (rx, ry) = TransformGrid(p.X, p.Y);
        return rx + ry;
    }

    /// <summary>Средняя глубина примитива — для сортировки слоёв с равной высотой.</summary>
    public double ShapeDepth(ShapeBase shape)
    {
        ArgumentNullException.ThrowIfNull(shape);

        var p = shape switch
        {
            PolygonShape polygon => AveragePoint(polygon.Points),
            LineShape line => AveragePoint(line.Points),
            EllipseShape ellipse => ellipse.Center,
            BoxShape box => new GridPoint(box.Origin.X + box.Width / 2, box.Origin.Y + box.Depth / 2),
            PyramidShape pyramid => new GridPoint(pyramid.Origin.X + pyramid.Width / 2, pyramid.Origin.Y + pyramid.Depth / 2),
            WallShape wall => new GridPoint((wall.A.X + wall.B.X) / 2, (wall.A.Y + wall.B.Y) / 2),
            ArcShape arc => arc.Center,
            _ => GridPoint.Center
        };

        return Depth(p);
    }

    private static GridPoint AveragePoint(List<GridPoint> points) =>
        points.Count == 0
            ? GridPoint.Center
            : new GridPoint(points.Average(p => p.X), points.Average(p => p.Y));

    private static int NormalizeQuarterTurns(int turns) => ((turns % 4) + 4) % 4;

    /// <summary>Переводит точку сетки с высотой z в экранные координаты.</summary>
    public ScreenPoint ToScreen(double x, double y, double z = 0)
    {
        var half = UnitWidth / 2;
        var quarter = UnitWidth / 4;

        // разворот ракурса вокруг центра тайла (0.5, 0.5) или центра сцены
        var (rx, ry) = TransformGrid(x, y);

        return new ScreenPoint(
            X: (rx - ry) * half + ScreenOffsetX,
            Y: (rx + ry) * quarter - z * half + ScreenOffsetY);
    }

    public ScreenPoint ToScreen(GridPoint p, double z = 0) => ToScreen(p.X, p.Y, z);

    /// <summary>
    /// Обратное преобразование плоскости z=0: по экранной точке возвращает координаты
    /// сетки. Используется для hit-test'а и позиционирования примитивов мышью.
    /// Это честная инверсия <see cref="ToScreen"/> — с учётом разворота ракурса.
    /// </summary>
    public GridPoint FromScreen(ScreenPoint p)
    {
        var half = UnitWidth / 2;
        var quarter = UnitWidth / 4;
        var a = (p.X - ScreenOffsetX) / half;        // = rx - ry
        var b = (p.Y - ScreenOffsetY) / quarter;     // = rx + ry
        var rx = (b + a) / 2;
        var ry = (b - a) / 2;

        // снимаем разворот вида вокруг центра сцены/тайла
        var (wx, wy) = RotateAround(rx, ry, RotationCenterX, RotationCenterY, -QuarterTurns);
        // снимаем сдвиг клетки и локальный поворот тайла в сцене
        var (lx, ly) = (wx - GridOffsetX, wy - GridOffsetY);
        var (fx, fy) = RotateAround(lx, ly, 0.5, 0.5, -LocalQuarterTurns);
        return new GridPoint(fx, fy);
    }

    /// <summary>
    /// Экранные центр и полуоси эллипса, лежащего в плоскости слоя.
    /// При развороте на 90/270° оси эллипса меняются местами, поэтому
    /// горизонтальная/вертикальная полуоси пересчитываются согласованно.
    /// </summary>
    public (ScreenPoint Center, double Rx, double Ry) EllipseToScreen(
        GridPoint center, double radiusX, double radiusY, double z = 0)
    {
        var c = ToScreen(center, z);

        // после поворота на 90° радиус, лежавший вдоль x, смотрит вдоль y и наоборот
        var quarter = UnitWidth / 4;
        var half = UnitWidth / 2;
        var (gx, gy) = EffectiveQuarterTurns % 2 == 0
            ? (Math.Abs(radiusX), Math.Abs(radiusY))
            : (Math.Abs(radiusY), Math.Abs(radiusX));

        return (c, gx * half, gy * quarter);
    }

    /// <summary>
    /// Преобразование координат сетки с учётом размещения тайла в сцене
    /// (локальный поворот + сдвиг клетки) и разворота всего вида.
    /// Для одиночного тайла совпадает с прежним поворотом вокруг (0.5; 0.5).
    /// </summary>
    private (double X, double Y) TransformGrid(double x, double y)
    {
        var (lx, ly) = RotateAround(x, y, 0.5, 0.5, LocalQuarterTurns);
        var (wx, wy) = (lx + GridOffsetX, ly + GridOffsetY);
        return RotateAround(wx, wy, RotationCenterX, RotationCenterY, QuarterTurns);
    }

    /// <summary>Поворот точки на четверть-обороты вокруг заданного центра.</summary>
    private static (double X, double Y) RotateAround(double x, double y, double cx, double cy, int turns)
    {
        var k = ((turns % 4) + 4) % 4;
        var dx = x - cx;
        var dy = y - cy;

        var (rx, ry) = k switch
        {
            1 => (-dy, dx),   // 90°
            2 => (-dx, -dy),  // 180°
            3 => (dy, -dx),   // 270°
            _ => (dx, dy)
        };

        return (cx + rx, cy + ry);
    }

    /// <summary>Экранный ромб, покрывающий единичный тайл (для сетки и фона).</summary>
    public List<ScreenPoint> TileOutline(double z = 0) =>
    [
        ToScreen(0, 0, z),
        ToScreen(1, 0, z),
        ToScreen(1, 1, z),
        ToScreen(0, 1, z)
    ];
}
