using AspStudio.Hubs;
using AspStudio.Models;
using AspStudio.Repositories;
using Microsoft.AspNetCore.SignalR;
using System.Net;

namespace AspStudio.Services.Monitoring;

public class AlertEvaluator : IAlertEvaluator
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AlertEvaluator> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, AlertState> _states = new(StringComparer.OrdinalIgnoreCase);

    public AlertEvaluator(IServiceScopeFactory scopeFactory, ILogger<AlertEvaluator> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task EvaluateAsync(ServerResourceSnapshot snapshot, MonitoringSetting settings, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var nowUtc = DateTime.UtcNow;
            var activeConditions = BuildConditions(snapshot, settings).ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);

            foreach (var condition in activeConditions.Values)
            {
                if (!_states.TryGetValue(condition.Key, out var state))
                {
                    state = new AlertState(nowUtc);
                    _states[condition.Key] = state;
                }

                if (!state.Triggered &&
                    (nowUtc - state.FirstSeenUtc).TotalSeconds >= settings.AlertPersistenceSeconds)
                {
                    await TriggerAlertAsync(condition, state, snapshot, settings, nowUtc, cancellationToken);
                }
            }

            foreach (var staleState in _states.Keys.Where(key => !activeConditions.ContainsKey(key)).ToList())
            {
                var state = _states[staleState];
                if (state.Triggered)
                {
                    await RecoverAlertAsync(staleState, settings, nowUtc, cancellationToken);
                }

                _states.Remove(staleState);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task TriggerAlertAsync(AlertCondition condition, AlertState state, ServerResourceSnapshot snapshot, MonitoringSetting settings, DateTime nowUtc, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IMonitoringRepository>();
            var diagnosticSnapshotService = scope.ServiceProvider.GetRequiredService<IDiagnosticSnapshotService>();
            var telegramNotifier = scope.ServiceProvider.GetRequiredService<ITelegramNotifier>();
            var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<MonitoringHub>>();

            var existingAlert = await repository.GetActiveAlertAsync(condition.Key, cancellationToken);
            if (existingAlert != null)
            {
                state.Triggered = true;
                return;
            }

            var diagnosticSnapshot = await diagnosticSnapshotService.CreateSnapshotAsync(condition.Key, condition.Message, snapshot, settings, cancellationToken);
            await repository.AddAlertAsync(new AlertRecord
            {
                AlertKey = condition.Key,
                AlertType = condition.Type,
                Severity = condition.Severity,
                Message = condition.Message,
                StartedAtUtc = state.FirstSeenUtc,
                TriggeredAtUtc = nowUtc,
                IsActive = true,
                DiagnosticSnapshotId = diagnosticSnapshot.Id
            }, cancellationToken);

            await telegramNotifier.SendAsync(settings, FormatAlertMessage(condition, snapshot), cancellationToken);
            await hubContext.Clients.All.SendAsync("headerStateChanged", cancellationToken);
            state.Triggered = true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to trigger alert {AlertKey}", condition.Key);
        }
    }

    private async Task RecoverAlertAsync(string alertKey, MonitoringSetting settings, DateTime nowUtc, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IMonitoringRepository>();
            var telegramNotifier = scope.ServiceProvider.GetRequiredService<ITelegramNotifier>();
            var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<MonitoringHub>>();
            var alert = await repository.GetActiveAlertAsync(alertKey, cancellationToken);

            if (alert == null)
            {
                return;
            }

            alert.IsActive = false;
            alert.RecoveredAtUtc = nowUtc;
            await repository.UpdateAlertAsync(alert, cancellationToken);

            await telegramNotifier.SendAsync(settings, $"<b>Recovered</b>{Environment.NewLine}{WebUtility.HtmlEncode(alert.Message)}", cancellationToken);
            await hubContext.Clients.All.SendAsync("headerStateChanged", cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to recover alert {AlertKey}", alertKey);
        }
    }

    private static IEnumerable<AlertCondition> BuildConditions(ServerResourceSnapshot snapshot, MonitoringSetting settings)
    {
        if (snapshot.CpuUsagePercent >= settings.CpuThresholdPercent)
        {
            yield return new AlertCondition(
                "cpu",
                "CPU",
                snapshot.CpuUsagePercent >= settings.CriticalCpuThresholdPercent ? "Critical" : "Warning",
                $"CPU usage is {snapshot.CpuUsagePercent:0.##}%.");
        }

        if (snapshot.MemoryUsagePercent >= settings.MemoryThresholdPercent)
        {
            yield return new AlertCondition(
                "memory",
                "Memory",
                "Warning",
                $"Memory usage is {snapshot.MemoryUsagePercent:0.##}%.");
        }

        if (snapshot.DiskUsagePercent >= settings.DiskThresholdPercent)
        {
            yield return new AlertCondition(
                "disk",
                "Disk",
                "Warning",
                $"Disk usage is {snapshot.DiskUsagePercent:0.##}%.");
        }

        if (snapshot.IisStatus.IsInstalled &&
            !string.Equals(snapshot.IisStatus.Status, "Running", StringComparison.OrdinalIgnoreCase))
        {
            yield return new AlertCondition(
                "iis",
                "IIS",
                "Critical",
                $"IIS service status is {snapshot.IisStatus.Status}.");
        }

        foreach (var service in snapshot.WatchedServices.Where(x => !x.IsRunning))
        {
            yield return new AlertCondition(
                $"service:{service.ServiceName}",
                "Windows Service",
                "Critical",
                $"Windows service {service.ServiceName} is {service.Status}.");
        }
    }

    private static string FormatAlertMessage(AlertCondition condition, ServerResourceSnapshot snapshot)
    {
        return string.Join(Environment.NewLine, new[]
        {
            $"<b>{WebUtility.HtmlEncode(condition.Severity)} alert</b>",
            WebUtility.HtmlEncode(condition.Message),
            $"CPU: {snapshot.CpuUsagePercent:0.##}%",
            $"Memory: {snapshot.MemoryUsagePercent:0.##}%",
            $"Disk: {snapshot.DiskUsagePercent:0.##}%",
            $"Time: {snapshot.CapturedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}"
        });
    }

    private sealed record AlertCondition(string Key, string Type, string Severity, string Message);

    private sealed class AlertState
    {
        public AlertState(DateTime firstSeenUtc)
        {
            FirstSeenUtc = firstSeenUtc;
        }

        public DateTime FirstSeenUtc { get; }

        public bool Triggered { get; set; }
    }
}
