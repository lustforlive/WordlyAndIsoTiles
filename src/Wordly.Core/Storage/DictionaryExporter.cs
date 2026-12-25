using System.Text.Json;
using Wordly.Core.Data;
using Wordly.Core.Models;

namespace Wordly.Core.Storage;

/// <summary>
/// Сохранение состояния приложения в файл и загрузка обратно.
/// Словарик сериализуется в JSON: файл можно переносить между устройствами,
/// версионировать и использовать из любого хоста (MAUI, Console, WPF...).
/// </summary>
public class DictionaryExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>Сохраняет словарик в JSON-файл. Возвращает число записанных слов.</summary>
    public async Task<int> ExportAsync(IEnumerable<WordEntry> words, string filePath)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var list = words.ToList();
        var dir = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        await using var stream = File.Create(filePath);
        await JsonSerializer.SerializeAsync(stream, list, JsonOptions).ConfigureAwait(false);
        return list.Count;
    }

    /// <summary>Загружает словарик из JSON-файла, созданного ExportAsync.</summary>
    public async Task<List<WordEntry>> ImportAsync(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        if (!File.Exists(filePath))
            throw new FileNotFoundException("Файл экспорта не найден.", filePath);

        await using var stream = File.OpenRead(filePath);
        var words = await JsonSerializer.DeserializeAsync<List<WordEntry>>(stream).ConfigureAwait(false);
        return words ?? new List<WordEntry>();
    }

    /// <summary>
    /// Импортирует слова в репозиторий, пропуская те, что уже есть в словарике
    /// (сравнение по слову без учёта регистра). Возвращает число добавленных слов.
    /// </summary>
    public async Task<int> ImportIntoAsync(IWordRepository repository, string filePath)
    {
        ArgumentNullException.ThrowIfNull(repository);

        var imported = await ImportAsync(filePath);
        var added = 0;

        foreach (var word in imported)
        {
            var existing = await repository.GetWordAsync(word.Word);
            if (existing != null) continue;

            word.Id = 0; // чтобы SQLite выдала новый Id
            await repository.SaveWordAsync(word);
            added++;
        }

        return added;
    }
}
