namespace AspStudio.Models;

public class DiagnosticSnapshot
{
    public long Id { get; set; }

    public DateTime CapturedAtUtc { get; set; }

    public string AlertKey { get; set; } = string.Empty;

    public string AlertMessage { get; set; } = string.Empty;

    public double CpuUsagePercent { get; set; }

    public double MemoryUsagePercent { get; set; }

    public double DiskUsagePercent { get; set; }

    public string TopCpuProcessesJson { get; set; } = "[]";

    public string TopMemoryProcessesJson { get; set; } = "[]";

    public string RunningServicesJson { get; set; } = "[]";

    public string IisStatusJson { get; set; } = "{}";

    public string RecentEventLogsJson { get; set; } = "[]";
}
