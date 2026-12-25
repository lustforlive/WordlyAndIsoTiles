namespace IsoTiles.Core.Models;

/// <summary>
/// Документ — редактируемый тайл: упорядоченный список слоёв.
/// Все изменения проходят через методы документа, которые поднимают
/// событие <see cref="Changed"/> — на него подписаны UI и история отмен.
/// </summary>
public sealed class TileDocument
{
    /// <summary>Сторона тайла в единицах сетки (задание требует тайлы 1x1).</summary>
    public const double TileSize = 1.0;

    public string Name { get; set; } = "Untitled";

    /// <summary>Цвет фона итоговой картинки (#RRGGBB, #AARRGGBB или "transparent").</summary>
    public string Background { get; set; } = "transparent";

    /// <summary>Слои снизу вверх. Индекс 0 — самый нижний.</summary>
    public List<Layer> Layers { get; set; } = new();

    /// <summary>Возникает при любом изменении модели.</summary>
    public event EventHandler? Changed;

    /// <summary>Вызывается методами изменения; хосты могут вызывать вручную.</summary>
    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    // ===== Операции со слоями =====

    /// <summary>Добавляет слой наверх и возвращает его.</summary>
    public Layer AddLayer(string? name = null, double elevation = 0)
    {
        var layer = new Layer(name ?? $"Слой {Layers.Count + 1}", elevation);
        Layers.Add(layer);
        NotifyChanged();
        return layer;
    }

    /// <summary>Удаляет слой. Возвращает true, если удалили.</summary>
    public bool RemoveLayer(Layer layer)
    {
        var removed = Layers.Remove(layer);
        if (removed) NotifyChanged();
        return removed;
    }

    /// <summary>
    /// Ставит слой на позицию согласно его высоте: список слоёв всегда идёт
    /// по возрастанию Elevation — «пирог» снизу вверх. Вызывается после
    /// изменения высоты слоя, чтобы порядок наложения совпадал с высотами.
    /// </summary>
    public void SortLayerIntoPlace(Layer layer)
    {
        var oldIndex = Layers.IndexOf(layer);
        if (oldIndex < 0) return;

        Layers.RemoveAt(oldIndex);

        // вставляем после всех слоёв, чья высота не больше нашей
        var insertAt = 0;
        for (var i = 0; i < Layers.Count; i++)
        {
            if (Layers[i].Elevation <= layer.Elevation) insertAt = i + 1;
            else break;
        }

        Layers.Insert(Math.Min(insertAt, Layers.Count), layer);
        NotifyChanged();
    }

    /// <summary>Перемещает слой на одну позицию вверх (ближе к зрителю).</summary>
    public bool MoveLayerUp(Layer layer)
    {
        var index = Layers.IndexOf(layer);
        if (index < 0 || index == Layers.Count - 1) return false;
        Layers.RemoveAt(index);
        Layers.Insert(index + 1, layer);
        NotifyChanged();
        return true;
    }

    /// <summary>Перемещает слой на одну позицию вниз (дальше от зрителя).</summary>
    public bool MoveLayerDown(Layer layer)
    {
        var index = Layers.IndexOf(layer);
        if (index <= 0) return false;
        Layers.RemoveAt(index);
        Layers.Insert(index - 1, layer);
        NotifyChanged();
        return true;
    }

    // ===== Операции с примитивами =====

    public void AddShape(Layer layer, ShapeBase shape)
    {
        layer.Shapes.Add(shape);
        NotifyChanged();
    }

    public bool RemoveShape(Layer layer, ShapeBase shape)
    {
        var removed = layer.Shapes.Remove(shape);
        if (removed) NotifyChanged();
        return removed;
    }

    /// <summary>Поднимает примитив на одну позицию в порядке отрисовки.</summary>
    public bool MoveShapeUp(Layer layer, ShapeBase shape)
    {
        var index = layer.Shapes.IndexOf(shape);
        if (index < 0 || index == layer.Shapes.Count - 1) return false;
        layer.Shapes.RemoveAt(index);
        layer.Shapes.Insert(index + 1, shape);
        NotifyChanged();
        return true;
    }

    /// <summary>Опускает примитив на одну позицию в порядке отрисовки.</summary>
    public bool MoveShapeDown(Layer layer, ShapeBase shape)
    {
        var index = layer.Shapes.IndexOf(shape);
        if (index <= 0) return false;
        layer.Shapes.RemoveAt(index);
        layer.Shapes.Insert(index - 1, shape);
        NotifyChanged();
        return true;
    }

    // ===== Служебное =====

    /// <summary>Полное количество видимых примитивов (для статистики/CLI).</summary>
    public int CountShapes() => Layers.Sum(l => l.Shapes.Count);

    /// <summary>Создаёт документ с одним пустым слоем-основанием.</summary>
    public static TileDocument CreateNew(string? name = null)
    {
        var doc = new TileDocument { Name = name ?? "Без имени" };
        doc.Layers.Add(new Layer("Основание", 0));
        return doc;
    }
}
