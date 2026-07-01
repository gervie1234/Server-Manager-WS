using AspStudio.Models;
using AspStudio.Repositories;
using System.Text.Json;

namespace AspStudio.Services.Monitoring;

public class PerformanceHistoryBackgroundService : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMonitoringState _monitoringState;
    private readonly ILogger<PerformanceHistoryBackgroundService> _logger;

    public PerformanceHistoryBackgroundService(
        IServiceScopeFactory scopeFactory,
        IMonitoringState monitoringState,
        ILogger<PerformanceHistoryBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _monitoringState = monitoringState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var delaySeconds = 60;

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var settingsService = scope.ServiceProvider.GetRequiredService<IMonitoringSettingsService>();
                var repository = scope.ServiceProvider.GetRequiredService<IMonitoringRepository>();
                var processCollector = scope.ServiceProvider.GetRequiredService<IProcessCollector>();
                var metricsCollector = scope.ServiceProvider.GetRequiredService<IServerMetricsCollector>();

                var settings = await settingsService.GetSettingsAsync(stoppingToken);
                delaySeconds = Math.Max(10, settings.PerformanceHistoryIntervalSeconds);

                var snapshot = _monitoringState.CurrentSnapshot ??
                    await metricsCollector.GetSnapshotAsync(settings, stoppingToken);
                var topProcesses = await processCollector.GetProcessesAsync(null, Math.Max(1, settings.TopProcessSampleSize), sortByCpu: true, stoppingToken);

                await repository.AddPerformanceHistoryAsync(new PerformanceHistory
                {
                    CapturedAtUtc = DateTime.UtcNow,
                    CpuUsagePercent = snapshot.CpuUsagePercent,
                    MemoryUsagePercent = snapshot.MemoryUsagePercent,
                    DiskUsagePercent = snapshot.DiskUsagePercent,
                    TopCpuProcessesJson = JsonSerializer.Serialize(topProcesses, JsonOptions)
                }, stoppingToken);

                var cutoffUtc = DateTime.UtcNow.AddDays(-Math.Max(1, settings.HistoryRetentionDays));
                await repository.DeletePerformanceHistoryOlderThanAsync(cutoffUtc, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Performance history loop failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
        }
    }
}
