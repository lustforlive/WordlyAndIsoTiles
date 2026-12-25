using IsoTiles.Core.History;
using IsoTiles.Core.Models;
using Xunit;

namespace IsoTiles.Core.Tests;

/// <summary>Тесты отмены/повтора действий.</summary>
public class UndoRedoTests
{
    private static TileDocument NewDoc()
    {
        var doc = TileDocument.CreateNew("t");
        return doc;
    }

    [Fact]
    public void FreshManager_CannotUndoOrRedo()
    {
        var doc = NewDoc();
        var history = new UndoRedoManager(doc);

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.False(history.Undo());
        Assert.False(history.Redo());
    }

    [Fact]
    public void Undo_RestoresRemovedLayer()
    {
        var doc = NewDoc();
        var history = new UndoRedoManager(doc);

        history.SavePoint();
        doc.AddLayer("second", 0.5);
        Assert.Equal(2, doc.Layers.Count);

        Assert.True(history.Undo());
        Assert.Single(doc.Layers);
        Assert.Equal("Основание", doc.Layers[0].Name);
    }

    [Fact]
    public void Redo_ReappliesUndoneChange()
    {
        var doc = NewDoc();
        var history = new UndoRedoManager(doc);

        history.SavePoint();
        doc.AddLayer("second");
        history.Undo();
        Assert.True(history.Redo());

        Assert.Equal(2, doc.Layers.Count);
        Assert.Equal("second", doc.Layers[1].Name);
    }

    [Fact]
    public void ChangeAfterUndo_ClearsRedoBranch()
    {
        var doc = NewDoc();
        var history = new UndoRedoManager(doc);

        history.SavePoint();
        doc.AddLayer("a");
        history.Undo();

        doc.AddLayer("b");      // новое изменение после отката
        Assert.False(history.CanRedo);
        Assert.Equal("b", doc.Layers[1].Name);
    }

    [Fact]
    public void PropertyEdit_IsUndoable()
    {
        // Внимание: снимковый undo создаёт объекты заново — ищем примитив по имени
        var doc = NewDoc();
        var history = new UndoRedoManager(doc);
        var shape = new PolygonShape { Name = "p", Fill = "#111111" };
        doc.AddShape(doc.Layers[0], shape);

        history.SavePoint();
        shape.Fill = "#222222";
        doc.NotifyChanged(); // контракт: после правки свойства уведомляем документ

        Assert.True(history.Undo());
        var restored = doc.Layers[0].Shapes.OfType<PolygonShape>().First(s => s.Name == "p");
        Assert.Equal("#111111", restored.Fill);

        Assert.True(history.Redo());
        var redone = doc.Layers[0].Shapes.OfType<PolygonShape>().First(s => s.Name == "p");
        Assert.Equal("#222222", redone.Fill);
    }

    [Fact]
    public void Limit_DropsOldestStates()
    {
        var doc = NewDoc();
        var history = new UndoRedoManager(doc, limit: 2);

        doc.AddLayer("a");
        history.SavePoint();
        doc.AddLayer("b");
        history.SavePoint();
        doc.AddLayer("c");
        history.SavePoint();
        doc.AddLayer("d");

        // 4 добавления, но лимит истории 2 — откатываются только последние 2
        Assert.True(history.Undo());
        Assert.True(history.Undo());
        Assert.False(history.CanUndo);
    }
}
