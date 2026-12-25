using IsoTiles.Core.Models;
using IsoTiles.Core.Projection;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>Тесты изометрической проекции 2:1.</summary>
public class IsoProjectionTests
{
    private readonly IsoProjection _pr = new(unitWidth: 64);

    [Fact]
    public void Origin_GoesToZero()
    {
        var p = _pr.ToScreen(0, 0, 0);
        Assert.Equal(0, p.X);
        Assert.Equal(0, p.Y);
    }

    [Fact]
    public void TileCenter_GoesStraightDown_HalfUnit()
    {
        // центр тайла (0.5, 0.5): x-y = 0, значит по X остаёмся на месте,
        // по Y опускаемся на (x+y)/4 * unit = 64/4 = 16
        var p = _pr.ToScreen(0.5, 0.5, 0);
        Assert.Equal(0, p.X);
        Assert.Equal(16, p.Y);
    }

    [Fact]
    public void UnitWidth_IsTheRhombusWidth()
    {
        var right = _pr.ToScreen(1, 0, 0);
        Assert.Equal(32, right.X);  // половина ширины ромба
        Assert.Equal(16, right.Y);
    }

    [Fact]
    public void Height_LiftsPointUp()
    {
        var ground = _pr.ToScreen(0.5, 0.5, 0);
        var lifted = _pr.ToScreen(0.5, 0.5, z: 1);
        Assert.Equal(ground.X, lifted.X);
        Assert.Equal(ground.Y - 32, lifted.Y); // высота 1 = пол-ширины ромба вверх
    }

    [Fact]
    public void FromScreen_InverseRoundTrip()
    {
        var original = new GridPoint(0.25, 0.75);
        var screen = _pr.ToScreen(original);
        var restored = _pr.FromScreen(screen);
        Assert.Equal(original.X, restored.X, 12);
        Assert.Equal(original.Y, restored.Y, 12);
    }

    [Fact]
    public void TileOutline_IsRhombusWith2To1Ratio()
    {
        var outline = _pr.TileOutline();
        Assert.Equal(4, outline.Count);

        // крайние точки ромба: левый (0,1), правый (1,0), верх (0,0), низ (1,1)
        var width = outline[1].X - outline[3].X;
        var height = outline[2].Y - outline[0].Y;
        Assert.Equal(64, width);
        Assert.Equal(32, height);
        Assert.Equal(2, width / height);
    }

    [Fact]
    public void InvalidUnitWidth_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new IsoProjection(0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void FromScreen_IsTrueInverse_ForEveryQuarterTurn(int turns)
    {
        var pr = new IsoProjection(64, turns);
        var original = new GridPoint(0.25, 0.75);
        var restored = pr.FromScreen(pr.ToScreen(original));
        Assert.Equal(original.X, restored.X, 12);
        Assert.Equal(original.Y, restored.Y, 12);
    }

    [Fact]
    public void Rotation_90_Degrees_TurnsRightCornerIntoBottomCorner()
    {
        var normal = new IsoProjection(64);
        var rotated = new IsoProjection(64, quarterTurns: 1);

        // (1,0) — правый угол ромба; после поворота на 90° он оказывается внизу (1,1)
        var p = rotated.ToScreen(1, 0);
        var expected = normal.ToScreen(1, 1);
        Assert.Equal(expected.X, p.X, 12);
        Assert.Equal(expected.Y, p.Y, 12);
    }

    [Fact]
    public void Rotation_180_Degrees_MapsOriginToOppositeCorner()
    {
        var normal = new IsoProjection(64);
        var rotated = new IsoProjection(64, quarterTurns: 2);
        var p = rotated.ToScreen(0, 0);
        var expected = normal.ToScreen(1, 1);
        Assert.Equal(expected.X, p.X, 12);
        Assert.Equal(expected.Y, p.Y, 12);
    }

    [Fact]
    public void Rotation_KeepsHeightVertical()
    {
        var pr = new IsoProjection(64, quarterTurns: 1);
        var ground = pr.ToScreen(0.5, 0.5, z: 0);
        var lifted = pr.ToScreen(0.5, 0.5, z: 1);

        Assert.Equal(ground.X, lifted.X, 12);
        Assert.Equal(ground.Y - 32, lifted.Y, 12);
    }

    [Fact]
    public void Ellipse_SwapsScreenAxes_OnQuarterTurn()
    {
        var normal = new IsoProjection(64);
        var rotated = new IsoProjection(64, quarterTurns: 1);

        var e0 = normal.EllipseToScreen(new GridPoint(0.5, 0.5), 0.2, 0.1);
        var e1 = rotated.EllipseToScreen(new GridPoint(0.5, 0.5), 0.2, 0.1);

        // после поворота на 90° большая полуось смотрит по другой экранной оси
        Assert.Equal(0.2 * 32, e0.Rx, 12);
        Assert.Equal(0.1 * 16, e0.Ry, 12);
        Assert.Equal(0.1 * 32, e1.Rx, 12);
        Assert.Equal(0.2 * 16, e1.Ry, 12);
    }
}
