using AspStudio.Models;

namespace AspStudio.Repositories;

public interface IMonitoringRepository
{
    Task<MonitoringSetting?> GetSettingsAsync(CancellationToken cancellationToken = default);

    Task SaveSettingsAsync(MonitoringSetting settings, CancellationToken cancellationToken = default);

    Task AddPerformanceHistoryAsync(PerformanceHistory history, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PerformanceHistory>> GetPerformanceHistoryAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default);

    Task DeletePerformanceHistoryOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);

    Task<DiagnosticSnapshot> AddDiagnosticSnapshotAsync(DiagnosticSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<AlertRecord> AddAlertAsync(AlertRecord alert, CancellationToken cancellationToken = default);

    Task UpdateAlertAsync(AlertRecord alert, CancellationToken cancellationToken = default);

    Task<AlertRecord?> GetActiveAlertAsync(string alertKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AlertRecord>> GetRecentAlertsAsync(int take, CancellationToken cancellationToken = default);

    Task<int> GetUnreadAlertCountAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AlertRecord>> GetNotificationAlertsAsync(int take, CancellationToken cancellationToken = default);

    Task MarkAlertAsReadAsync(long alertId, CancellationToken cancellationToken = default);

    Task MarkAllAlertsAsReadAsync(CancellationToken cancellationToken = default);
}
