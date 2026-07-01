using AspStudio.Models;
using AspStudio.Repositories;
using AspStudio.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AspStudio.Controllers;

[Authorize]
public class ServerMonitorController : Controller
{
    private readonly IMonitoringSettingsService _settingsService;
    private readonly IServerMetricsCollector _metricsCollector;
    private readonly IMonitoringState _monitoringState;
    private readonly IProcessCollector _processCollector;
    private readonly IWindowsServiceCollector _serviceCollector;
    private readonly IScheduledTaskCollector _scheduledTaskCollector;
    private readonly IIisCollector _iisCollector;
    private readonly IEventLogCollector _eventLogCollector;
    private readonly IMonitoringRepository _repository;

    public ServerMonitorController(
        IMonitoringSettingsService settingsService,
        IServerMetricsCollector metricsCollector,
        IMonitoringState monitoringState,
        IProcessCollector processCollector,
        IWindowsServiceCollector serviceCollector,
        IScheduledTaskCollector scheduledTaskCollector,
        IIisCollector iisCollector,
        IEventLogCollector eventLogCollector,
        IMonitoringRepository repository)
    {
        _settingsService = settingsService;
        _metricsCollector = metricsCollector;
        _monitoringState = monitoringState;
        _processCollector = processCollector;
        _serviceCollector = serviceCollector;
        _scheduledTaskCollector = scheduledTaskCollector;
        _iisCollector = iisCollector;
        _eventLogCollector = eventLogCollector;
        _repository = repository;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetSettingsAsync(cancellationToken);
        var snapshot = _monitoringState.CurrentSnapshot ??
            await _metricsCollector.GetSnapshotAsync(settings, cancellationToken);

        return View(new MonitoringDashboardViewModel
        {
            Settings = settings,
            Snapshot = snapshot
        });
    }

    public async Task<IActionResult> Processes(string? processName, CancellationToken cancellationToken)
    {
        var processes = await _processCollector.GetProcessesAsync(processName, null, sortByCpu: false, cancellationToken);
        return View(new ProcessMonitorViewModel
        {
            ProcessName = processName,
            Processes = processes
        });
    }

    public async Task<IActionResult> Services(CancellationToken cancellationToken)
    {
        return View(new ServicesViewModel
        {
            Services = await _serviceCollector.GetServicesAsync(cancellationToken)
        });
    }

    public async Task<IActionResult> ScheduledTasks(CancellationToken cancellationToken)
    {
        return View(new ScheduledTasksViewModel
        {
            Tasks = await _scheduledTaskCollector.GetScheduledTasksAsync(cancellationToken)
        });
    }

    public async Task<IActionResult> Iis(CancellationToken cancellationToken)
    {
        return View(new IisMonitorViewModel
        {
            IisStatus = await _iisCollector.GetIisStatusAsync(cancellationToken)
        });
    }

    public async Task<IActionResult> Events(DateTime? fromDate, string? severity, string? source, string? logName, CancellationToken cancellationToken)
    {
        var fromUtc = fromDate.HasValue
            ? DateTime.SpecifyKind(fromDate.Value, DateTimeKind.Local).ToUniversalTime()
            : DateTime.UtcNow.AddHours(-24);

        return View(new EventViewerViewModel
        {
            FromDate = fromDate,
            Severity = severity,
            Source = source,
            LogName = logName,
            Entries = await _eventLogCollector.GetRecentEventsAsync(fromUtc, severity, source, logName, 500, cancellationToken)
        });
    }

    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var toUtc = DateTime.UtcNow;
        var fromUtc = toUtc.AddHours(-24);

        return View(new PerformanceHistoryViewModel
        {
            History = await _repository.GetPerformanceHistoryAsync(fromUtc, toUtc, cancellationToken)
        });
    }

    public async Task<IActionResult> Alerts(CancellationToken cancellationToken)
    {
        return View(new AlertsViewModel
        {
            Alerts = await _repository.GetRecentAlertsAsync(100, cancellationToken)
        });
    }

    public async Task<IActionResult> Settings(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetSettingsAsync(cancellationToken);
        return View(ToViewModel(settings));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(MonitoringSettingsViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await _settingsService.SaveSettingsAsync(model, cancellationToken);
        TempData["StatusMessage"] = "Monitoring settings updated.";
        return RedirectToAction(nameof(Settings));
    }

    private static MonitoringSettingsViewModel ToViewModel(MonitoringSetting settings)
    {
        return new MonitoringSettingsViewModel
        {
            MonitoringIntervalSeconds = settings.MonitoringIntervalSeconds,
            DashboardRefreshIntervalSeconds = settings.DashboardRefreshIntervalSeconds,
            PerformanceHistoryIntervalSeconds = settings.PerformanceHistoryIntervalSeconds,
            CpuThresholdPercent = settings.CpuThresholdPercent,
            MemoryThresholdPercent = settings.MemoryThresholdPercent,
            DiskThresholdPercent = settings.DiskThresholdPercent,
            CriticalCpuThresholdPercent = settings.CriticalCpuThresholdPercent,
            AlertPersistenceSeconds = settings.AlertPersistenceSeconds,
            HistoryRetentionDays = settings.HistoryRetentionDays,
            TopProcessSampleSize = settings.TopProcessSampleSize,
            DiagnosticProcessSampleSize = settings.DiagnosticProcessSampleSize,
            EventLogLookbackMinutes = settings.EventLogLookbackMinutes,
            WatchedServices = settings.WatchedServices,
            TelegramEnabled = settings.TelegramEnabled,
            TelegramBotToken = settings.TelegramBotToken,
            TelegramChatId = settings.TelegramChatId
        };
    }
}
