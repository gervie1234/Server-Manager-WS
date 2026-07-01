using AspStudio.Models;

namespace AspStudio.Services.Monitoring;

public interface IMonitoringSettingsService
{
    Task<MonitoringSetting> GetSettingsAsync(CancellationToken cancellationToken = default);

    Task SaveSettingsAsync(MonitoringSettingsViewModel model, CancellationToken cancellationToken = default);
}

public interface IServerMetricsCollector
{
    Task<ServerResourceSnapshot> GetSnapshotAsync(MonitoringSetting settings, CancellationToken cancellationToken = default);
}

public interface IProcessCollector
{
    Task<IReadOnlyList<ProcessSnapshot>> GetProcessesAsync(string? processName, int? take, bool sortByCpu, CancellationToken cancellationToken = default);
}

public interface IWindowsServiceCollector
{
    Task<IReadOnlyList<ServiceSnapshot>> GetServicesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ServiceSnapshot>> GetServicesAsync(IEnumerable<string> serviceNames, CancellationToken cancellationToken = default);
}

public interface IScheduledTaskCollector
{
    Task<IReadOnlyList<ScheduledTaskSnapshot>> GetScheduledTasksAsync(CancellationToken cancellationToken = default);
}

public interface IIisCollector
{
    Task<IisStatusSnapshot> GetIisStatusAsync(CancellationToken cancellationToken = default);
}

public interface IEventLogCollector
{
    Task<IReadOnlyList<EventLogSnapshot>> GetRecentEventsAsync(DateTime? fromDateUtc, string? severity, string? source, string? logName, int take, CancellationToken cancellationToken = default);
}

public interface IDiagnosticSnapshotService
{
    Task<DiagnosticSnapshot> CreateSnapshotAsync(string alertKey, string alertMessage, ServerResourceSnapshot resourceSnapshot, MonitoringSetting settings, CancellationToken cancellationToken = default);
}

public interface IAlertEvaluator
{
    Task EvaluateAsync(ServerResourceSnapshot snapshot, MonitoringSetting settings, CancellationToken cancellationToken = default);
}

public interface ITelegramNotifier
{
    Task SendAsync(MonitoringSetting settings, string message, CancellationToken cancellationToken = default);
}

public interface IMonitoringState
{
    ServerResourceSnapshot? CurrentSnapshot { get; }

    void SetSnapshot(ServerResourceSnapshot snapshot);
}

public interface IHeaderSearchService
{
    Task<IReadOnlyList<HeaderSearchResultViewModel>> SearchAsync(string? term, CancellationToken cancellationToken = default);
}
