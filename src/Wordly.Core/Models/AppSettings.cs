namespace Wordly.Core.Models;

/// <summary>Тема оформления приложения.</summary>
public enum AppTheme
{
    System,
    Light,
    Dark
}

/// <summary>
/// Пользовательские настройки приложения.
/// Сохраняются в JSON-файл (см. Wordly.Core.Settings.JsonSettingsStore),
/// поэтому работают одинаково в MAUI, Console и любом другом хосте.
/// </summary>
public class AppSettings
{
    /// <summary>Тема оформления: системная / светлая / тёмная.</summary>
    public AppTheme Theme { get; set; } = AppTheme.System;

    /// <summary>Сколько карточек показывать за одну сессию флешкарт.</summary>
    public int CardsPerSession { get; set; } = 10;

    /// <summary>
    /// Режим флешкарт: true — показывать слово и вспоминать определение,
    /// false — показывать определение и вспоминать слово.
    /// </summary>
    public bool WordToFront { get; set; } = true;

    /// <summary>
    /// Режим проверки во флешкартах: true (по умолчанию) — пользователь печатает
    /// русский перевод, приложение проверяет автоматически; false — классические
    /// карточки-самопроверка («знаю» / «не знаю»).
    /// </summary>
    public bool TypeAnswerMode { get; set; } = true;

    /// <summary>
    /// Уровень языка (CEFR) для новых слов: A1, A2, B1, B2, C1, C2 или any.
    /// Уровень «накопительный»: для B1 предлагаются слова A1, A2 и B1.
    /// </summary>
    public string WordLevel { get; set; } = "A1";

    /// <summary>Язык карточек для изучения (код: en, de, es…). Ответ всегда вводится по-русски.</summary>
    public string LearningLanguage { get; set; } = "en";

    /// <summary>Путь к файлу базы данных (заполняется хостом при запуске).</summary>
    public string DatabasePath { get; set; } = string.Empty;

    /// <summary>Возвращает настройки по умолчанию.</summary>
    public static AppSettings Default => new();
}
