using AspStudio.Data;
using AspStudio.Models;
using Microsoft.EntityFrameworkCore;

namespace AspStudio.Repositories;

public class MonitoringRepository : IMonitoringRepository
{
    private const int SettingsId = 1;
    private readonly ApplicationDbContext _context;

    public MonitoringRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public Task<MonitoringSetting?> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        return _context.MonitoringSettings.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == SettingsId, cancellationToken);
    }

    public async Task SaveSettingsAsync(MonitoringSetting settings, CancellationToken cancellationToken = default)
    {
        settings.Id = SettingsId;
        settings.UpdatedAtUtc = DateTime.UtcNow;

        var exists = await _context.MonitoringSettings.AnyAsync(x => x.Id == SettingsId, cancellationToken);
        if (exists)
        {
            _context.MonitoringSettings.Update(settings);
        }
        else
        {
            await _context.MonitoringSettings.AddAsync(settings, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task AddPerformanceHistoryAsync(PerformanceHistory history, CancellationToken cancellationToken = default)
    {
        await _context.PerformanceHistories.AddAsync(history, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PerformanceHistory>> GetPerformanceHistoryAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        return await _context.PerformanceHistories.AsNoTracking()
            .Where(x => x.CapturedAtUtc >= fromUtc && x.CapturedAtUtc <= toUtc)
            .OrderBy(x => x.CapturedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task DeletePerformanceHistoryOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        var oldRows = await _context.PerformanceHistories
            .Where(x => x.CapturedAtUtc < cutoffUtc)
            .ToListAsync(cancellationToken);

        if (oldRows.Count == 0)
        {
            return;
        }

        _context.PerformanceHistories.RemoveRange(oldRows);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<DiagnosticSnapshot> AddDiagnosticSnapshotAsync(DiagnosticSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        await _context.DiagnosticSnapshots.AddAsync(snapshot, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return snapshot;
    }

    public async Task<AlertRecord> AddAlertAsync(AlertRecord alert, CancellationToken cancellationToken = default)
    {
        await _context.AlertRecords.AddAsync(alert, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return alert;
    }

    public async Task UpdateAlertAsync(AlertRecord alert, CancellationToken cancellationToken = default)
    {
        _context.AlertRecords.Update(alert);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task<AlertRecord?> GetActiveAlertAsync(string alertKey, CancellationToken cancellationToken = default)
    {
        return _context.AlertRecords
            .FirstOrDefaultAsync(x => x.AlertKey == alertKey && x.IsActive, cancellationToken);
    }

    public async Task<IReadOnlyList<AlertRecord>> GetRecentAlertsAsync(int take, CancellationToken cancellationToken = default)
    {
        return await _context.AlertRecords.AsNoTracking()
            .Include(x => x.DiagnosticSnapshot)
            .OrderByDescending(x => x.TriggeredAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public Task<int> GetUnreadAlertCountAsync(CancellationToken cancellationToken = default)
    {
        return _context.AlertRecords.CountAsync(x => !x.IsRead, cancellationToken);
    }

    public async Task<IReadOnlyList<AlertRecord>> GetNotificationAlertsAsync(int take, CancellationToken cancellationToken = default)
    {
        return await _context.AlertRecords.AsNoTracking()
            .OrderBy(x => x.IsRead)
            .ThenByDescending(x => x.TriggeredAtUtc)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task MarkAlertAsReadAsync(long alertId, CancellationToken cancellationToken = default)
    {
        var alert = await _context.AlertRecords.FirstOrDefaultAsync(x => x.Id == alertId, cancellationToken);
        if (alert == null || alert.IsRead)
        {
            return;
        }

        alert.IsRead = true;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAllAlertsAsReadAsync(CancellationToken cancellationToken = default)
    {
        var unreadAlerts = await _context.AlertRecords
            .Where(x => !x.IsRead)
            .ToListAsync(cancellationToken);

        if (unreadAlerts.Count == 0)
        {
            return;
        }

        foreach (var alert in unreadAlerts)
        {
            alert.IsRead = true;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
