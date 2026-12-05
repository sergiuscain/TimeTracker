namespace TimeTracker.Core;

public class TimeTrackerOptions
{
    /// <summary>
    /// Период ожидания (в секундах) перед закрытием сессии при неактивности.
    /// Позволяет избежать фрагментации сессий при кратковременных переключениях окон.
    /// </summary>
    public int GracePeriodSeconds { get; set; } = 120;

    /// <summary>
    /// Минимальная длительность сессии (в секундах).
    /// Сессии короче этого значения удаляются вместо сохранения.
    /// </summary>
    public int MinSessionDurationSeconds { get; set; } = 10;
}