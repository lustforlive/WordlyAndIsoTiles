using Wordly.Core.Models;

namespace Wordly.Core.Settings;

/// <summary>Хранилище пользовательских настроек (тема, размер сессии и т.д.).</summary>
public interface ISettingsStore
{
    /// <summary>Текущие настройки (загружаются при первом обращении).</summary>
    AppSettings Settings { get; }

    /// <summary>Сохраняет настройки в файл.</summary>
    Task SaveAsync();

    /// <summary>Заново загружает настройки из файла.</summary>
    Task ReloadAsync();
}
