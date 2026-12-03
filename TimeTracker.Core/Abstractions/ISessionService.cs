using TimeTracker.Core.Entities;

namespace TimeTracker.Core.Abstractions;

public interface ISessionService
{
    /// <summary>Один цикл опроса: старт/тик/стоп сессий. Вызывается воркером.</summary>
    Task TickAsync(CancellationToken ct = default);

    /// <summary>Восстановление после крэша: закрыть «висящие» сессии по heartbeat.</summary>
    Task RecoverAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Session>> GetActiveSessionsAsync(CancellationToken ct = default);
}