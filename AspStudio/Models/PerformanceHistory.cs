namespace AspStudio.Models;

public class PerformanceHistory
{
    public long Id { get; set; }

    public DateTime CapturedAtUtc { get; set; }

    public double CpuUsagePercent { get; set; }

    public double MemoryUsagePercent { get; set; }

    public double DiskUsagePercent { get; set; }

    public string TopCpuProcessesJson { get; set; } = "[]";
}
