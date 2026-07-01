using AspStudio.Helpers;
using AspStudio.Hubs;
using AspStudio.Models;
using AspStudio.Repositories;
using Microsoft.AspNetCore.SignalR;

namespace AspStudio.Services.Monitoring;

public class ServerMonitoringBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<MonitoringHub> _hubContext;
    private readonly IMonitoringState _monitoringState;
    private readonly ILogger<ServerMonitoringBackgroundService> _logger;

    public ServerMonitoringBackgroundService(
        IServiceScopeFactory scopeFactory,
        IHubContext<MonitoringHub> hubContext,
        IMonitoringState monitoringState,
        ILogger<ServerMonitoringBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _hubContext = hubContext;
        _monitoringState = monitoringState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delaySeconds = 15;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<IMonitoringSettingsService>();
                var metricsCollector = scope.ServiceProvider.GetRequiredService<IServerMetricsCollector>();
                var alertEvaluator = scope.ServiceProvider.GetRequiredService<IAlertEvaluator>();

                var settings = await settingsService.GetSettingsAsync(stoppingToken);
                delaySeconds = Math.Max(1, settings.MonitoringIntervalSeconds);

                var snapshot = await metricsCollector.GetSnapshotAsync(settings, stoppingToken);
                var repository = scope.ServiceProvider.GetRequiredService<IMonitoringRepository>();
                var telegramNotifier = scope.ServiceProvider.GetRequiredService<ITelegramNotifier>();

                await TrackServerBootAsync(snapshot, settings, repository, telegramNotifier, stoppingToken);
                _monitoringState.SetSnapshot(snapshot);

                await _hubContext.Clients.All.SendAsync("serverStatsUpdated", snapshot, stoppingToken);
                await alertEvaluator.EvaluateAsync(snapshot, settings, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Monitoring loop failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
        }
    }

    private static async Task TrackServerBootAsync(
        ServerResourceSnapshot snapshot,
        MonitoringSetting settings,
        IMonitoringRepository repository,
        ITelegramNotifier telegramNotifier,
        CancellationToken cancellationToken)
    {
        if (snapshot.Uptime <= TimeSpan.Zero)
        {
            return;
        }

        var observedBootUtc = snapshot.CapturedAtUtc.Subtract(snapshot.Uptime);
        if (settings.LastObservedBootUtc is null)
        {
            settings.LastObservedBootUtc = observedBootUtc;
            await repository.SaveSettingsAsync(settings, cancellationToken);
            return;
        }

        var previousBootUtc = settings.LastObservedBootUtc.Value;
        if (Math.Abs((observedBootUtc - previousBootUtc).TotalSeconds) <= 60)
        {
            return;
        }

        settings.LastObservedBootUtc = observedBootUtc;
        await repository.SaveSettingsAsync(settings, cancellationToken);

        if (observedBootUtc > previousBootUtc)
        {
            var message = "Server Monitor alert: Unexpected server restart detected. " +
                $"Boot time: {observedBootUtc:yyyy-MM-dd HH:mm:ss} UTC. " +
                $"Current uptime: {MonitoringFormat.Duration(snapshot.Uptime)}.";
            await telegramNotifier.SendAsync(settings, message, cancellationToken);
        }
    }
}
