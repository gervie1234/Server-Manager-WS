namespace AspStudio.Options;

public class MonitoringOptions
{
    public int MonitoringIntervalSeconds { get; set; }

    public int DashboardRefreshIntervalSeconds { get; set; }

    public int PerformanceHistoryIntervalSeconds { get; set; }

    public double CpuThresholdPercent { get; set; }

    public double MemoryThresholdPercent { get; set; }

    public double DiskThresholdPercent { get; set; }

    public double CriticalCpuThresholdPercent { get; set; }

    public int AlertPersistenceSeconds { get; set; }

    public int HistoryRetentionDays { get; set; }

    public int TopProcessSampleSize { get; set; }

    public int DiagnosticProcessSampleSize { get; set; }

    public int EventLogLookbackMinutes { get; set; }

    public string[] WatchedServices { get; set; } = [];
}
