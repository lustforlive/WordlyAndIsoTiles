using SQLite;
using Wordly.Core.Data;
using Wordly.Core.Models;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тест миграции: база, созданная до появления поля Translation,
/// должна автоматически получить новую колонку при открытии.
/// </summary>
public class WordlyDatabaseMigrationTests : IDisposable
{
    private readonly string _tempDir;

    public WordlyDatabaseMigrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "wordly-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* ignore */ }
    }

    [Fact]
    public async Task LegacyDatabase_GetsTranslationColumn_OnOpen()
    {
        var path = Path.Combine(_tempDir, "legacy.db3");

        // 1. Создаём «старую» базу со схемой до появления Translation
        var connection = new SQLiteAsyncConnection(path);
        {
            await connection.ExecuteAsync("""
                CREATE TABLE IF NOT EXISTS WordEntry (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Word TEXT,
                    Definition TEXT,
                    PartOfSpeech TEXT,
                    Phonetic TEXT,
                    AudioUrl TEXT,
                    Example TEXT,
                    Synonyms TEXT,
                    AddedAt TEXT,
                    LeitnerBox INTEGER,
                    NextReviewAt TEXT,
                    TimesShown INTEGER,
                    TimesCorrect INTEGER,
                    Note TEXT
                )
                """);
            await connection.ExecuteAsync(
                "INSERT INTO WordEntry (Word, Definition) VALUES ('old', 'старое слово')");
        }
        await connection.CloseAsync();

        // 2. Открываем её новым WordlyDatabase — должна выполниться миграция
        var db = new WordlyDatabase(path);
        var legacy = await db.GetWordAsync("old");
        Assert.NotNull(legacy);

        // 3. Новые слова с переводом сохраняются и читаются
        await db.SaveWordAsync(new WordEntry { Word = "house", Translation = "дом, здание" });
        var loaded = await db.GetWordAsync("HOUSE");

        Assert.NotNull(loaded);
        Assert.Equal("дом, здание", loaded!.Translation);
    }

    [Fact]
    public async Task LatinTransliterationTranslations_AreCleared_OnOpen()
    {
        var path = Path.Combine(_tempDir, "translit.db3");

        // 1. Создаём базу и кладём запись с транслитерацией (как это делал MyMemory)
        var connection = new SQLiteAsyncConnection(path);
        await connection.CreateTableAsync<WordEntry>();
        await connection.ExecuteAsync(
            "INSERT INTO WordEntry (Word, Definition, Translation, LeitnerBox) " +
            "VALUES ('hungry', 'Feeling a desire to eat.', 'chuvstvo goloda', 2)");
        await connection.ExecuteAsync(
            "INSERT INTO WordEntry (Word, Definition, Translation, LeitnerBox) " +
            "VALUES ('house', 'A building.', 'дом', 1)");
        await connection.CloseAsync();

        // 2. Открываем новой базой — транслитерация должна быть сброшена, кириллица остаться
        var db = new WordlyDatabase(path);

        var hungry = await db.GetWordAsync("hungry");
        Assert.NotNull(hungry);
        Assert.Equal(string.Empty, hungry!.Translation); // транслит сброшен — карточка попросит ввод

        var house = await db.GetWordAsync("house");
        Assert.NotNull(house);
        Assert.Equal("дом", house!.Translation); // кириллический перевод не тронут
    }
}
