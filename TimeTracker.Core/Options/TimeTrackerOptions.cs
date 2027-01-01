namespace TimeTracker.Core;

public class TimeTrackerOptions
{
    public bool BrowserFallback { get; set; }
    public bool JournalUntrackedDomains { get; set; }
    /// <summary>
    /// Период ожидания (в секундах) перед закрытием сессии при неактивности.
    /// Позволяет избежать фрагментации сессий при кратковременных переключениях окон.
    /// </summary>
    public int GracePeriodSeconds { get; set; } = 30;

    /// <summary>
    /// Минимальная длительность сессии (в секундах).
    /// Сессии короче этого значения удаляются вместо сохранения.
    /// </summary>
    public int MinActiveSessionDurationSeconds { get; set; } = 10;
}
