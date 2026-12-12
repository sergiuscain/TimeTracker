using TimeTracker.Core.Abstractions;

namespace TimeTracker.Api.Workers;

public class MonitoringWorker : BackgroundService
{
    private readonly SemaphoreSlim _gate;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MonitoringWorker> _logger;

    public MonitoringWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<MonitoringWorker> logger, SemaphoreSlim gate)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _gate = gate;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        bool recover = true;
        using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
            await _gate.WaitAsync(stoppingToken);
            try
            {
                ISessionService sessionService = scope.ServiceProvider.GetRequiredService<ISessionService>();
                if (recover) await sessionService.RecoverAsync(stoppingToken);
                recover = false;
                await sessionService.TickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                recover = true;
                _logger.LogError(ex, "Tick failed");
            }
            finally { _gate.Release(); }
        }
    }
}