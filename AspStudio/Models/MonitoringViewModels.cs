using System.ComponentModel.DataAnnotations;

namespace AspStudio.Models;

public class ServerResourceSnapshot
{
    public DateTime CapturedAtUtc { get; set; }

    public double CpuUsagePercent { get; set; }

    public double MemoryUsagePercent { get; set; }

    public double DiskUsagePercent { get; set; }

    public long TotalMemoryBytes { get; set; }

    public long AvailableMemoryBytes { get; set; }

    public TimeSpan Uptime { get; set; }

    public int RunningProcessCount { get; set; }

    public int RunningServiceCount { get; set; }

    public IisStatusSnapshot IisStatus { get; set; } = new();

    public IReadOnlyList<ServiceSnapshot> WatchedServices { get; set; } = [];

    public string LastUpdateText => CapturedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
}

public class DiskUsageSnapshot
{
    public string Name { get; set; } = string.Empty;

    public double UsagePercent { get; set; }

    public long TotalBytes { get; set; }

    public long FreeBytes { get; set; }
}

public class ProcessSnapshot
{
    public string Name { get; set; } = string.Empty;

    public int ProcessId { get; set; }

    public double CpuUsagePercent { get; set; }

    public long MemoryBytes { get; set; }

    public int ThreadCount { get; set; }

    public int HandleCount { get; set; }

    public DateTime? StartTime { get; set; }

    public TimeSpan? RunningTime { get; set; }
}

public class ServiceSnapshot
{
    public string ServiceName { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string StartupType { get; set; } = string.Empty;

    public TimeSpan? RunningTime { get; set; }

    public bool IsRunning => string.Equals(Status, "Running", StringComparison.OrdinalIgnoreCase);
}

public class ScheduledTaskSnapshot
{
    public string TaskName { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime? LastRun { get; set; }

    public DateTime? NextRun { get; set; }

    public string LastResult { get; set; } = string.Empty;
}

public class IisStatusSnapshot
{
    public bool IsInstalled { get; set; }

    public string Status { get; set; } = "Not installed";

    public IReadOnlyList<IisItemSnapshot> Websites { get; set; } = [];

    public IReadOnlyList<IisItemSnapshot> ApplicationPools { get; set; } = [];

    public IReadOnlyList<WorkerProcessSnapshot> WorkerProcesses { get; set; } = [];
}

public class IisItemSnapshot
{
    public string Name { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
}

public class WorkerProcessSnapshot
{
    public int ProcessId { get; set; }

    public string ApplicationPool { get; set; } = string.Empty;

    public long MemoryBytes { get; set; }

    public DateTime? StartTime { get; set; }
}

public class EventLogSnapshot
{
    public DateTime? TimeCreated { get; set; }

    public string LogName { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public int EventId { get; set; }

    public string Message { get; set; } = string.Empty;
}

public class MonitoringDashboardViewModel
{
    public ServerResourceSnapshot Snapshot { get; set; } = new();

    public MonitoringSetting Settings { get; set; } = new();
}

public class ProcessMonitorViewModel
{
    public string? ProcessName { get; set; }

    public IReadOnlyList<ProcessSnapshot> Processes { get; set; } = [];
}

public class ServicesViewModel
{
    public IReadOnlyList<ServiceSnapshot> Services { get; set; } = [];
}

public class ScheduledTasksViewModel
{
    public IReadOnlyList<ScheduledTaskSnapshot> Tasks { get; set; } = [];
}

public class IisMonitorViewModel
{
    public IisStatusSnapshot IisStatus { get; set; } = new();
}

public class EventViewerViewModel
{
    public DateTime? FromDate { get; set; }

    public string? Severity { get; set; }

    public string? Source { get; set; }

    public string? LogName { get; set; }

    public IReadOnlyList<EventLogSnapshot> Entries { get; set; } = [];
}

public class PerformanceHistoryViewModel
{
    public IReadOnlyList<PerformanceHistory> History { get; set; } = [];
}

public class AlertsViewModel
{
    public IReadOnlyList<AlertRecord> Alerts { get; set; } = [];
}

public class MonitoringSettingsViewModel
{
    [Range(1, 300)]
    public int MonitoringIntervalSeconds { get; set; }

    [Range(1, 300)]
    public int DashboardRefreshIntervalSeconds { get; set; }

    [Range(10, 3600)]
    public int PerformanceHistoryIntervalSeconds { get; set; }

    [Range(1, 100)]
    public double CpuThresholdPercent { get; set; }

    [Range(1, 100)]
    public double MemoryThresholdPercent { get; set; }

    [Range(1, 100)]
    public double DiskThresholdPercent { get; set; }

    [Range(1, 100)]
    public double CriticalCpuThresholdPercent { get; set; }

    [Range(5, 3600)]
    public int AlertPersistenceSeconds { get; set; }

    [Range(1, 365)]
    public int HistoryRetentionDays { get; set; }

    [Range(1, 50)]
    public int TopProcessSampleSize { get; set; }

    [Range(1, 100)]
    public int DiagnosticProcessSampleSize { get; set; }

    [Range(1, 1440)]
    public int EventLogLookbackMinutes { get; set; }

    public string WatchedServices { get; set; } = string.Empty;

    public bool TelegramEnabled { get; set; }

    [StringLength(512)]
    public string TelegramBotToken { get; set; } = string.Empty;

    [StringLength(128)]
    public string TelegramChatId { get; set; } = string.Empty;
}

public class HeaderStateViewModel
{
    public string UserDisplayName { get; set; } = string.Empty;

    public string StatusText { get; set; } = "Online";

    public string StatusSeverity { get; set; } = "Online";

    public string StatusIconClass { get; set; } = "fa fa-circle text-success";

    public int UnreadAlertCount { get; set; }

    public IReadOnlyList<HeaderNotificationViewModel> Notifications { get; set; } = [];
}

public class HeaderNotificationViewModel
{
    public long? Id { get; set; }

    public string Severity { get; set; } = "Information";

    public string IconClass { get; set; } = "fa fa-info-circle text-info";

    public string Description { get; set; } = string.Empty;

    public string TimestampText { get; set; } = string.Empty;

    public bool IsRead { get; set; }
}

public class HeaderSearchResultViewModel
{
    public string Category { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string IconClass { get; set; } = "fa fa-search";
}
