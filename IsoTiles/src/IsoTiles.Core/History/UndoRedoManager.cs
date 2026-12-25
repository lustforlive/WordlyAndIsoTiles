using System.Text.Json;
using IsoTiles.Core.Models;

namespace IsoTiles.Core.History;

/// <summary>
/// История отмен/повтора на основе снимков состояния документа.
/// Снимок — JSON документа: для тайлов из десятков примитивов это дёшево,
/// зато механизм абсолютно надёжен для любого набора операций
/// (добавление слоёв, правка цветов, перетаскивание и т.д.).
/// Хранится не более <see cref="Limit"/> шагов назад.
/// </summary>
public sealed class UndoRedoManager
{
    public const int DefaultLimit = 50;

    private readonly TileDocument _document;
    private readonly int _limit;
    private readonly Stack<string> _undo = new();
    private string? _redoState;
    private string _currentState;
    private bool _restoring;

    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redoState != null;

    public UndoRedoManager(TileDocument document, int limit = DefaultLimit)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
        _limit = Math.Max(1, limit);
        _currentState = Snapshot();

        // каждое изменение модели обновляет текущее состояние
        document.Changed += (_, _) => OnChanged();
    }

    /// <summary>Запомнить текущее состояние как точку отката (вызвать ПЕРЕД изменением).</summary>
    public void SavePoint()
    {
        _undo.Push(_currentState);
        while (_undo.Count > _limit) _undo.TryPop(out _);
        _redoState = null;
        _currentState = Snapshot();
    }

    /// <summary>Откатить последнее изменение. Возвращает true, если было что отменять.</summary>
    public bool Undo()
    {
        if (!CanUndo) return false;
        _redoState = _currentState;
        _currentState = _undo.Pop();
        Apply(_currentState);
        return true;
    }

    /// <summary>Повторить отменённое изменение. Возвращает true, если было что повторять.</summary>
    public bool Redo()
    {
        if (!CanRedo) return false;
        _undo.Push(_currentState);
        _currentState = _redoState!;
        _redoState = null;
        Apply(_currentState);
        return true;
    }

    private void OnChanged()
    {
        if (_restoring) return;

        // Изменение после Undo сбрасывает ветку redo (классическое поведение редакторов)
        _redoState = null;
        _currentState = Snapshot();
    }

    private string Snapshot() =>
        JsonSerializer.Serialize(_document, IsoTilesJson.Options);

    private void Apply(string state)
    {
        var restored = JsonSerializer.Deserialize<TileDocument>(state, IsoTilesJson.Options)
                       ?? throw new InvalidDataException("Повреждённый снимок истории.");

        // Заменяем содержимое документа на восстановленное, не подменяя сам объект,
        // чтобы ссылки UI и подписки событий сохранились.
        // Внимание: объекты слоёв и примитивов создаются заново —
        // после Undo/Redo UI должен перечитать модель (например, по имени).
        _restoring = true;
        try
        {
            _document.Name = restored.Name;
            _document.Background = restored.Background;
            _document.Layers.Clear();
            _document.Layers.AddRange(restored.Layers);
            _document.NotifyChanged();
        }
        finally
        {
            _restoring = false;
        }
    }
}

/// <summary>Единые настройки JSON для библиотеки.</summary>
public static class IsoTilesJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { Persistence.ShapeBaseConverter.Instance }
    };
}
