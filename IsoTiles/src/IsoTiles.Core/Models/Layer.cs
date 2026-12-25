namespace IsoTiles.Core.Models;

/// <summary>
/// Слой тайла. Слои наслаиваются друг на друга «как пирог»:
/// каждый следующий слой приподнят над предыдущим на свою высоту (Elevation).
/// Порядок слоёв в списке = порядок наложения снизу вверх.
/// </summary>
public sealed class Layer
{
    public string Name { get; set; } = "Layer";

    /// <summary>Высота слоя над основанием тайла (в единицах сетки).</summary>
    public double Elevation { get; set; }

    /// <summary>Слой можно временно скрыть, не удаляя его.</summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>Примитивы слоя в порядке отрисовки.</summary>
    public List<ShapeBase> Shapes { get; set; } = new();

    public Layer() { }

    public Layer(string name, double elevation = 0)
    {
        Name = name;
        Elevation = elevation;
    }

    public override string ToString() => $"{Name} @ {Elevation:0.##}";
}
