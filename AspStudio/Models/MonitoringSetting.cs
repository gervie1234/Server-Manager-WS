using System.ComponentModel.DataAnnotations;

namespace AspStudio.Models;

public class MonitoringSetting
{
    public int Id { get; set; }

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

    public bool TelegramEnabled { get; set; }

    [StringLength(512)]
    public string TelegramBotToken { get; set; } = string.Empty;

    [StringLength(128)]
    public string TelegramChatId { get; set; } = string.Empty;

    public string WatchedServices { get; set; } = string.Empty;

    public DateTime? LastObservedBootUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
