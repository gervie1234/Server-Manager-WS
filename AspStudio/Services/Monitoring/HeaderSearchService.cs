using AspStudio.Models;
using AspStudio.Repositories;

namespace AspStudio.Services.Monitoring;

public class HeaderSearchService : IHeaderSearchService
{
    private readonly IWindowsServiceCollector _serviceCollector;
    private readonly IScheduledTaskCollector _scheduledTaskCollector;
    private readonly IIisCollector _iisCollector;
    private readonly IEventLogCollector _eventLogCollector;
    private readonly IMonitoringRepository _repository;

    public HeaderSearchService(
        IWindowsServiceCollector serviceCollector,
        IScheduledTaskCollector scheduledTaskCollector,
        IIisCollector iisCollector,
        IEventLogCollector eventLogCollector,
        IMonitoringRepository repository)
    {
        _serviceCollector = serviceCollector;
        _scheduledTaskCollector = scheduledTaskCollector;
        _iisCollector = iisCollector;
        _eventLogCollector = eventLogCollector;
        _repository = repository;
    }

    public async Task<IReadOnlyList<HeaderSearchResultViewModel>> SearchAsync(string? term, CancellationToken cancellationToken = default)
    {
        term = term?.Trim();
        if (string.IsNullOrWhiteSpace(term) || term.Length < 2)
        {
            return [];
        }

        var results = new List<HeaderSearchResultViewModel>();
        await AddProcessResultsAsync(results, term, cancellationToken);
        await AddServiceResultsAsync(results, term, cancellationToken);
        await AddScheduledTaskResultsAsync(results, term, cancellationToken);
        await AddIisResultsAsync(results, term, cancellationToken);
        await AddEventResultsAsync(results, term, cancellationToken);
        await AddAlertResultsAsync(results, term, cancellationToken);
        AddSettingsResults(results, term);

        return results.Take(30).ToList();
    }

    private static async Task AddProcessResultsAsync(List<HeaderSearchResultViewModel> results, string term, CancellationToken cancellationToken)
    {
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
                            Url = $"/ServerMonitor/Processes?processName={Uri.EscapeDataString(process.ProcessName)}",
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
                    Url = "/ServerMonitor/Services",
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
                    Url = "/ServerMonitor/ScheduledTasks",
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
                    Url = "/ServerMonitor/Iis",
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
                    Url = "/ServerMonitor/Iis",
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
                    Url = $"/ServerMonitor/Events?severity={Uri.EscapeDataString(x.Severity)}&source={Uri.EscapeDataString(x.Source)}",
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
                Url = "/ServerMonitor/Alerts",
                IconClass = "fa fa-bell"
            }));
    }

    private static void AddSettingsResults(List<HeaderSearchResultViewModel> results, string term)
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
                Url = "/ServerMonitor/Settings",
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
}
