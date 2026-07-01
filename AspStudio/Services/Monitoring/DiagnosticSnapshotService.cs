using AspStudio.Models;
using AspStudio.Repositories;
using System.Text.Json;

namespace AspStudio.Services.Monitoring;

public class DiagnosticSnapshotService : IDiagnosticSnapshotService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IProcessCollector _processCollector;
    private readonly IWindowsServiceCollector _serviceCollector;
    private readonly IIisCollector _iisCollector;
    private readonly IEventLogCollector _eventLogCollector;
    private readonly IMonitoringRepository _repository;

    public DiagnosticSnapshotService(
        IProcessCollector processCollector,
        IWindowsServiceCollector serviceCollector,
        IIisCollector iisCollector,
        IEventLogCollector eventLogCollector,
        IMonitoringRepository repository)
    {
        _processCollector = processCollector;
        _serviceCollector = serviceCollector;
        _iisCollector = iisCollector;
        _eventLogCollector = eventLogCollector;
        _repository = repository;
    }

    public async Task<DiagnosticSnapshot> CreateSnapshotAsync(string alertKey, string alertMessage, ServerResourceSnapshot resourceSnapshot, MonitoringSetting settings, CancellationToken cancellationToken = default)
    {
        var processSampleSize = Math.Max(1, settings.DiagnosticProcessSampleSize);
        var topCpuProcesses = await _processCollector.GetProcessesAsync(null, processSampleSize, sortByCpu: true, cancellationToken);
        var allProcesses = await _processCollector.GetProcessesAsync(null, null, sortByCpu: false, cancellationToken);
        var topMemoryProcesses = allProcesses
            .OrderByDescending(x => x.MemoryBytes)
            .Take(processSampleSize)
            .ToList();
        var runningServices = (await _serviceCollector.GetServicesAsync(cancellationToken))
            .Where(x => x.IsRunning)
            .ToList();
        var iisStatus = await _iisCollector.GetIisStatusAsync(cancellationToken);
        var fromUtc = DateTime.UtcNow.AddMinutes(-Math.Max(1, settings.EventLogLookbackMinutes));
        var events = await _eventLogCollector.GetRecentEventsAsync(fromUtc, null, null, null, 100, cancellationToken);

        var snapshot = new DiagnosticSnapshot
        {
            CapturedAtUtc = DateTime.UtcNow,
            AlertKey = alertKey,
            AlertMessage = alertMessage,
            CpuUsagePercent = resourceSnapshot.CpuUsagePercent,
            MemoryUsagePercent = resourceSnapshot.MemoryUsagePercent,
            DiskUsagePercent = resourceSnapshot.DiskUsagePercent,
            TopCpuProcessesJson = JsonSerializer.Serialize(topCpuProcesses, JsonOptions),
            TopMemoryProcessesJson = JsonSerializer.Serialize(topMemoryProcesses, JsonOptions),
            RunningServicesJson = JsonSerializer.Serialize(runningServices, JsonOptions),
            IisStatusJson = JsonSerializer.Serialize(iisStatus, JsonOptions),
            RecentEventLogsJson = JsonSerializer.Serialize(events, JsonOptions)
        };

        return await _repository.AddDiagnosticSnapshotAsync(snapshot, cancellationToken);
    }
}
