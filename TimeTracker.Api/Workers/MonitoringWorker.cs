using TimeTracker.Core.Abstractions;

namespace TimeTracker.Api.Workers;

public class MonitoringWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MonitoringWorker> _logger;

    public MonitoringWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<MonitoringWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 1. Восстановление после крэша — до первого тика
        await using (AsyncServiceScope scope = _scopeFactory.CreateAsyncScope())
        {
            try
            {
                ISessionService sessionService = scope.ServiceProvider.GetRequiredService<ISessionService>();
                await sessionService.RecoverAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Recovery failed");
            }
        }

        // 2. Цикл опроса
        using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
            try
            {
                ISessionService sessionService = scope.ServiceProvider.GetRequiredService<ISessionService>();
                await sessionService.TickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Tick failed");
            }
        }
    }
}