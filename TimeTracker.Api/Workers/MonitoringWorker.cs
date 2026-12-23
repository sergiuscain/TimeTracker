using System.Text.Json;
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
            string? discoveredApplication = null;
            try
            {
                ISessionService sessionService = scope.ServiceProvider.GetRequiredService<ISessionService>();
                if (recover) await sessionService.RecoverAsync(stoppingToken);
                recover = false;
                discoveredApplication = await sessionService.TickAsync(stoppingToken);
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

            // The desktop process reads this line from the sidecar's redirected stdout.
            if (discoveredApplication is not null)
            {
                try
                {
                    Console.WriteLine($"TIMETRACKER_NEW_APPLICATION {JsonSerializer.Serialize(discoveredApplication)}");
                }
                catch (IOException ex)
                {
                    _logger.LogWarning(ex, "Could not report application discovery to the desktop");
                }
            }
        }
    }
}