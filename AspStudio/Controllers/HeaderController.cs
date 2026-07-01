using AspStudio.Models;
using AspStudio.Repositories;
using AspStudio.Services.Monitoring;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using AspStudio.Hubs;
using System.Security.Claims;

namespace AspStudio.Controllers;

[Authorize]
public class HeaderController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly IMonitoringSettingsService _settingsService;
    private readonly IMonitoringState _monitoringState;
    private readonly IServerMetricsCollector _metricsCollector;
    private readonly IWindowsServiceCollector _serviceCollector;
    private readonly IScheduledTaskCollector _scheduledTaskCollector;
    private readonly IIisCollector _iisCollector;
    private readonly IEventLogCollector _eventLogCollector;
    private readonly IMonitoringRepository _repository;
    private readonly IHubContext<MonitoringHub> _hubContext;

    public HeaderController(
        UserManager<IdentityUser> userManager,
        IMonitoringSettingsService settingsService,
        IMonitoringState monitoringState,
        IServerMetricsCollector metricsCollector,
        IWindowsServiceCollector serviceCollector,
        IScheduledTaskCollector scheduledTaskCollector,
        IIisCollector iisCollector,
        IEventLogCollector eventLogCollector,
        IMonitoringRepository repository,
        IHubContext<MonitoringHub> hubContext)
    {
        _userManager = userManager;
        _settingsService = settingsService;
        _monitoringState = monitoringState;
        _metricsCollector = metricsCollector;
        _serviceCollector = serviceCollector;
        _scheduledTaskCollector = scheduledTaskCollector;
        _iisCollector = iisCollector;
        _eventLogCollector = eventLogCollector;
        _repository = repository;
        _hubContext = hubContext;
    }

    [HttpGet]
    public async Task<IActionResult> State(CancellationToken cancellationToken)
    {
        return Json(await BuildStateAsync(cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Search(string? term, CancellationToken cancellationToken)
    {
        term = term?.Trim();
        if (string.IsNullOrWhiteSpace(term) || term.Length < 2)
        {
            return Json(Array.Empty<HeaderSearchResultViewModel>());
        }

        var results = new List<HeaderSearchResultViewModel>();
        await AddProcessResultsAsync(results, term, cancellationToken);
        await AddServiceResultsAsync(results, term, cancellationToken);
        await AddScheduledTaskResultsAsync(results, term, cancellationToken);
        await AddIisResultsAsync(results, term, cancellationToken);
        await AddEventResultsAsync(results, term, cancellationToken);
        await AddAlertResultsAsync(results, term, cancellationToken);
        AddSettingsResults(results, term);

        return Json(results.Take(30).ToList());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAsRead(long id, CancellationToken cancellationToken)
    {
        await _repository.MarkAlertAsReadAsync(id, cancellationToken);
        await _hubContext.Clients.All.SendAsync("headerStateChanged", cancellationToken);
        return Json(await BuildStateAsync(cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
    {
        await _repository.MarkAllAlertsAsReadAsync(cancellationToken);
        await _hubContext.Clients.All.SendAsync("headerStateChanged", cancellationToken);
        return Json(await BuildStateAsync(cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RestartMonitoring(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetSettingsAsync(cancellationToken);
        var snapshot = await _metricsCollector.GetSnapshotAsync(settings, cancellationToken);
        _monitoringState.SetSnapshot(snapshot);
        await _hubContext.Clients.All.SendAsync("serverStatsUpdated", snapshot, cancellationToken);
        TempData["StatusMessage"] = "Monitoring snapshot refreshed.";
        return RedirectToAction("Index", "ServerMonitor");
    }

    private async Task<HeaderStateViewModel> BuildStateAsync(CancellationToken cancellationToken)
    {
        var settings = await _settingsService.GetSettingsAsync(cancellationToken);
        var snapshot = _monitoringState.CurrentSnapshot;
        var notifications = await _repository.GetNotificationAlertsAsync(8, cancellationToken);
        var status = CalculateStatus(snapshot, settings);
        var userDisplayName = await GetUserDisplayNameAsync();

        var items = notifications
            .Select(ToNotification)
            .ToList();

        if (snapshot != null)
        {
            items.Add(new HeaderNotificationViewModel
            {
                Severity = "Information",
                IconClass = "fa fa-circle-info text-info",
                Description = "Server monitor is online.",
                TimestampText = snapshot.CapturedAtUtc.ToLocalTime().ToString("MMM d, h:mm tt"),
                IsRead = true
            });
        }

        return new HeaderStateViewModel
        {
            UserDisplayName = userDisplayName,
            StatusText = status.Text,
            StatusSeverity = status.Severity,
            StatusIconClass = status.IconClass,
            UnreadAlertCount = await _repository.GetUnreadAlertCountAsync(cancellationToken),
            Notifications = items
        };
    }

    private async Task<string> GetUserDisplayNameAsync()
    {
        var fullName = User.FindFirstValue("FullName");
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            return fullName;
        }

        var givenName = User.FindFirstValue(ClaimTypes.GivenName);
        var surname = User.FindFirstValue(ClaimTypes.Surname);
        fullName = string.Join(" ", new[] { givenName, surname }.Where(x => !string.IsNullOrWhiteSpace(x)));
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            return fullName;
        }

        var user = await _userManager.GetUserAsync(User);
        return user?.Email ?? User.Identity?.Name ?? "Account";
    }

    private static HeaderStatus CalculateStatus(ServerResourceSnapshot? snapshot, MonitoringSetting settings)
    {
        if (snapshot == null)
        {
            return new HeaderStatus("Starting", "Warning", "fa fa-circle text-warning");
        }

        var critical = snapshot.CpuUsagePercent >= settings.CriticalCpuThresholdPercent ||
            (snapshot.IisStatus.IsInstalled && !string.Equals(snapshot.IisStatus.Status, "Running", StringComparison.OrdinalIgnoreCase)) ||
            snapshot.WatchedServices.Any(x => !x.IsRunning);

        if (critical)
        {
            return new HeaderStatus("Critical", "Critical", "fa fa-circle text-danger");
        }

        var warning = snapshot.CpuUsagePercent >= settings.CpuThresholdPercent ||
            snapshot.MemoryUsagePercent >= settings.MemoryThresholdPercent ||
            snapshot.DiskUsagePercent >= settings.DiskThresholdPercent;

        return warning
            ? new HeaderStatus("Warning", "Warning", "fa fa-circle text-warning")
            : new HeaderStatus("Online", "Online", "fa fa-circle text-success");
    }

    private static HeaderNotificationViewModel ToNotification(AlertRecord alert)
    {
        return new HeaderNotificationViewModel
        {
            Id = alert.Id,
            Severity = alert.Severity,
            IconClass = IconForSeverity(alert.Severity),
            Description = alert.Message,
            TimestampText = alert.TriggeredAtUtc.ToLocalTime().ToString("MMM d, h:mm tt"),
            IsRead = alert.IsRead
        };
    }

    private async Task AddProcessResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
        var processUrl = Url.Action("Processes", "ServerMonitor") ?? "/ServerMonitor/Processes";
        await Task.Run(() =>
        {
            foreach (var process in System.Diagnostics.Process.GetProcesses())
            {
                using (process)
                {
                    if (results.Count(x => x.Category == "Processes") >= 5)
                    {
                        break;
                    }

                    try
                    {
                        if (!Contains(process.ProcessName, term))
                        {
                            continue;
                        }

                        results.Add(new HeaderSearchResultViewModel
                        {
                            Category = "Processes",
                            Title = process.ProcessName,
                            Description = $"PID {process.Id}",
                            Url = $"{processUrl}?processName={Uri.EscapeDataString(process.ProcessName)}",
                            IconClass = "fa fa-microchip"
                        });
                    }
                    catch
                    {
                    }
                }
            }
        }, cancellationToken);
    }

    private async Task AddServiceResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
        try
        {
            var services = await _serviceCollector.GetServicesAsync(cancellationToken);
            results.AddRange(services
                .Where(x => Contains(x.ServiceName, term) || Contains(x.DisplayName, term) || Contains(x.Status, term))
                .Take(5)
                .Select(x => new HeaderSearchResultViewModel
                {
                    Category = "Windows Services",
                    Title = x.DisplayName,
                    Description = $"{x.ServiceName} - {x.Status}",
                    Url = Url.Action("Services", "ServerMonitor") ?? "/ServerMonitor/Services",
                    IconClass = "fa fa-gears"
                }));
        }
        catch
        {
        }
    }

    private async Task AddScheduledTaskResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
        try
        {
            var tasks = await _scheduledTaskCollector.GetScheduledTasksAsync(cancellationToken);
            results.AddRange(tasks
                .Where(x => Contains(x.TaskName, term) || Contains(x.Status, term) || Contains(x.LastResult, term))
                .Take(5)
                .Select(x => new HeaderSearchResultViewModel
                {
                    Category = "Scheduled Tasks",
                    Title = x.TaskName,
                    Description = $"{x.Status} - Last result {x.LastResult}",
                    Url = Url.Action("ScheduledTasks", "ServerMonitor") ?? "/ServerMonitor/ScheduledTasks",
                    IconClass = "fa fa-calendar-check"
                }));
        }
        catch
        {
        }
    }

    private async Task AddIisResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
        try
        {
            var iis = await _iisCollector.GetIisStatusAsync(cancellationToken);
            results.AddRange(iis.Websites
                .Where(x => Contains(x.Name, term) || Contains(x.Status, term))
                .Take(5)
                .Select(x => new HeaderSearchResultViewModel
                {
                    Category = "IIS Websites",
                    Title = x.Name,
                    Description = x.Status,
                    Url = Url.Action("Iis", "ServerMonitor") ?? "/ServerMonitor/Iis",
                    IconClass = "fa fa-globe"
                }));

            results.AddRange(iis.ApplicationPools
                .Where(x => Contains(x.Name, term) || Contains(x.Status, term))
                .Take(5)
                .Select(x => new HeaderSearchResultViewModel
                {
                    Category = "Application Pools",
                    Title = x.Name,
                    Description = x.Status,
                    Url = Url.Action("Iis", "ServerMonitor") ?? "/ServerMonitor/Iis",
                    IconClass = "fa fa-layer-group"
                }));
        }
        catch
        {
        }
    }

    private async Task AddEventResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
        try
        {
            var events = await _eventLogCollector.GetRecentEventsAsync(DateTime.UtcNow.AddHours(-24), null, null, null, 100, cancellationToken);
            results.AddRange(events
                .Where(x => Contains(x.Severity, term) || Contains(x.Source, term) || Contains(x.Message, term))
                .Take(5)
                .Select(x => new HeaderSearchResultViewModel
                {
                    Category = "Event Logs",
                    Title = $"{x.Severity} - {x.Source}",
                    Description = Trim(x.Message, 90),
                    Url = Url.Action("Events", "ServerMonitor", new { severity = x.Severity, source = x.Source }) ?? "/ServerMonitor/Events",
                    IconClass = "fa fa-triangle-exclamation"
                }));
        }
        catch
        {
        }
    }

    private async Task AddAlertResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
        var alerts = await _repository.GetRecentAlertsAsync(100, cancellationToken);
        results.AddRange(alerts
            .Where(x => Contains(x.Severity, term) || Contains(x.AlertType, term) || Contains(x.Message, term))
            .Take(5)
            .Select(x => new HeaderSearchResultViewModel
            {
                Category = "Alerts",
                Title = $"{x.Severity} {x.AlertType}",
                Description = x.Message,
                Url = Url.Action("Alerts", "ServerMonitor") ?? "/ServerMonitor/Alerts",
                IconClass = "fa fa-bell"
            }));
    }

    private void AddSettingsResults(List<HeaderSearchResultViewModel> results, string term)
    {
        var settings = new[]
        {
            "Monitoring Interval",
            "Dashboard Refresh Interval",
            "CPU Threshold",
            "Memory Threshold",
            "Disk Threshold",
            "History Retention Days",
            "Telegram Notifications",
            "Watched Services"
        };

        results.AddRange(settings
            .Where(x => Contains(x, term))
            .Take(5)
            .Select(x => new HeaderSearchResultViewModel
            {
                Category = "Settings",
                Title = x,
                Description = "Monitoring configuration",
                Url = Url.Action("Settings", "ServerMonitor") ?? "/ServerMonitor/Settings",
                IconClass = "fa fa-sliders"
            }));
    }

    private static bool Contains(string? value, string term)
    {
        return value?.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string Trim(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength] + "...";
    }

    private static string IconForSeverity(string severity)
    {
        return severity.Equals("Critical", StringComparison.OrdinalIgnoreCase)
            ? "fa fa-circle-exclamation text-danger"
            : severity.Equals("Warning", StringComparison.OrdinalIgnoreCase)
                ? "fa fa-triangle-exclamation text-warning"
                : "fa fa-circle-info text-info";
    }

    private sealed record HeaderStatus(string Text, string Severity, string IconClass);
}
