using Wordly.Core.Models;
using Wordly.Core.Settings;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты пользовательских настроек: загрузка по умолчанию, сохранение
/// и повторное чтение, устойчивость к повреждённому файлу.
/// </summary>
public class JsonSettingsStoreTests : IDisposable
{
    private readonly string _tempDir;

    public JsonSettingsStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "wordly-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { /* ignore */ }
    }

    private string SettingsPath => Path.Combine(_tempDir, "settings.json");

    [Fact]
    public async Task MissingFile_FallsBackToDefaults()
    {
        var store = new JsonSettingsStore(SettingsPath);

        await store.ReloadAsync();

        Assert.Equal(AppTheme.System, store.Settings.Theme);
        Assert.Equal(10, store.Settings.CardsPerSession);
        Assert.True(store.Settings.WordToFront);
    }

    [Fact]
    public async Task Save_Reload_PreservesValues()
    {
        var store = new JsonSettingsStore(SettingsPath);
        await store.ReloadAsync();
        store.Settings.Theme = AppTheme.Dark;
        store.Settings.CardsPerSession = 25;
        store.Settings.WordToFront = false;
        store.Settings.DatabasePath = "/custom/wordly.db3";

        await store.SaveAsync();

        var store2 = new JsonSettingsStore(SettingsPath);
        await store2.ReloadAsync();
        Assert.Equal(AppTheme.Dark, store2.Settings.Theme);
        Assert.Equal(25, store2.Settings.CardsPerSession);
        Assert.False(store2.Settings.WordToFront);
        Assert.Equal("/custom/wordly.db3", store2.Settings.DatabasePath);
    }

    [Fact]
    public async Task CorruptedFile_FallsBackToDefaults()
    {
        await File.WriteAllTextAsync(SettingsPath, "{ this is not valid json !!!");

        var store = new JsonSettingsStore(SettingsPath);
        await store.ReloadAsync();

        Assert.Equal(AppSettings.Default.CardsPerSession, store.Settings.CardsPerSession);
    }

    [Fact]
    public async Task SettingsFile_IsHumanReadableJson()
    {
        var store = new JsonSettingsStore(SettingsPath);
        await store.ReloadAsync();
        store.Settings.Theme = AppTheme.Light;

        await store.SaveAsync();

        var text = await File.ReadAllTextAsync(SettingsPath);
        Assert.Contains("\"Theme\"", text);
        Assert.Contains("\"Light\"", text);
    }
}
