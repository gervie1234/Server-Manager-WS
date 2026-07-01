namespace AspStudio.Helpers;

public static class MonitoringFormat
{
    public static string Bytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)Math.Max(0, bytes);
        var unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return $"{value:0.##} {units[unit]}";
    }

    public static string Duration(TimeSpan? duration)
    {
        if (!duration.HasValue)
        {
            return "-";
        }

        return duration.Value.TotalDays >= 1
            ? $"{(int)duration.Value.TotalDays}d {duration.Value.Hours}h {duration.Value.Minutes}m"
            : $"{duration.Value.Hours}h {duration.Value.Minutes}m {duration.Value.Seconds}s";
    }

    public static string PercentBadge(double value, double warningThreshold, double dangerThreshold)
    {
        if (value >= dangerThreshold)
        {
            return "bg-danger";
        }

        if (value >= warningThreshold)
        {
            return "bg-warning text-dark";
        }

        return "bg-success";
    }

    public static string StatusBadge(string status)
    {
        if (string.Equals(status, "Running", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Started", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Ready", StringComparison.OrdinalIgnoreCase))
        {
            return "bg-success";
        }

        if (string.Equals(status, "Stopped", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Critical", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Error", StringComparison.OrdinalIgnoreCase))
        {
            return "bg-danger";
        }

        if (string.Equals(status, "Warning", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "Paused", StringComparison.OrdinalIgnoreCase))
        {
            return "bg-warning text-dark";
        }

        return "bg-secondary";
    }
}
