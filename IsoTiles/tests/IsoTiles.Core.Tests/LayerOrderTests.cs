using IsoTiles.Core.Models;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>
/// Тесты порядка слоёв: список всегда отсортирован по возрастанию высоты
/// («пирог» снизу вверх) после правки высот.
/// </summary>
public class LayerOrderTests
{
    private static TileDocument NewDoc() => TileDocument.CreateNew();

    [Fact]
    public void SortLayerIntoPlace_MovesLayerByElevation()
    {
        var doc = NewDoc();
        var a = doc.AddLayer("низ", 0);
        var b = doc.AddLayer("середина", 0.3);
        var c = doc.AddLayer("верх", 0.6);

        // поднимаем «середину» выше «верха» — она должна встать наверх
        b.Elevation = 0.9;
        doc.SortLayerIntoPlace(b);

        Assert.Equal(["Основание", "низ", "верх", "середина"], doc.Layers.Select(l => l.Name));
    }

    [Fact]
    public void SortLayerIntoPlace_LowersLayer()
    {
        var doc = NewDoc();
        doc.AddLayer("низ", 0);
        var b = doc.AddLayer("высокая", 0.5);
        var c = doc.AddLayer("низкая", 0.2);

        // «высокая» опускается ниже «низкой»
        b.Elevation = 0.1;
        doc.SortLayerIntoPlace(b);

        // правило связанных высот: слой с той же высотой встаёт ПОСЛЕ существующих
        Assert.Equal(["Основание", "низ", "высокая", "низкая"], doc.Layers.Select(l => l.Name).ToList());
    }

    [Fact]
    public void SortLayerIntoPlace_SameElevation_StaysAfterExisting()
    {
        var doc = NewDoc();
        doc.AddLayer("первый", 0.2);
        var second = doc.AddLayer("второй", 0.2);

        // та же высота — вставляем после существующих (стабильность)
        doc.SortLayerIntoPlace(second);

        Assert.Equal("второй", doc.Layers.Last().Name);
    }

    [Fact]
    public void SortLayerIntoPlace_UnknownLayer_DoesNothing()
    {
        var doc = NewDoc();
        var stranger = new Layer("чужой", 5);

        doc.SortLayerIntoPlace(stranger);

        Assert.Single(doc.Layers);
    }

    [Fact]
    public void AddLayer_AlwaysAppends()
    {
        var doc = NewDoc();
        doc.AddLayer("a", 0);
        doc.AddLayer("b", 0.1);

        Assert.Equal("b", doc.Layers.Last().Name);
    }
}
