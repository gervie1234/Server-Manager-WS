using AspStudio.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Globalization;

namespace AspStudio.Services.Monitoring;

public class ScheduledTaskCollector : IScheduledTaskCollector
{
    private readonly ILogger<ScheduledTaskCollector> _logger;

    public ScheduledTaskCollector(ILogger<ScheduledTaskCollector> logger)
    {
        _logger = logger;
    }

    public async Task<IReadOnlyList<ScheduledTaskSnapshot>> GetScheduledTasksAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        try
        {
            using var process = new System.Diagnostics.Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = "/Query /FO CSV /V",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            return ParseCsv(output);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to enumerate scheduled tasks");
            return [];
        }
    }

    private static IReadOnlyList<ScheduledTaskSnapshot> ParseCsv(string output)
    {
        var rows = output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        if (rows.Length < 2)
        {
            return [];
        }

        var headers = ParseCsvLine(rows[0]);
        var tasks = new List<ScheduledTaskSnapshot>();

        foreach (var row in rows.Skip(1))
        {
            var values = ParseCsvLine(row);
            if (values.Count != headers.Count)
            {
                continue;
            }

            var record = headers
                .Select((header, index) => new { header, value = values[index] })
                .ToDictionary(x => x.header, x => x.value, StringComparer.OrdinalIgnoreCase);

            tasks.Add(new ScheduledTaskSnapshot
            {
                TaskName = GetValue(record, "TaskName").TrimStart('\\'),
                Status = GetValue(record, "Status"),
                LastRun = ParseDate(GetValue(record, "Last Run Time")),
                NextRun = ParseDate(GetValue(record, "Next Run Time")),
                LastResult = GetValue(record, "Last Result")
            });
        }

        return tasks.OrderBy(x => x.TaskName).ToList();
    }

    private static List<string> ParseCsvLine(string line)
    {
        var values = new List<string>();
        var current = new List<char>();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var character = line[i];
            if (character == '"' && i + 1 < line.Length && line[i + 1] == '"')
            {
                current.Add('"');
                i++;
                continue;
            }

            if (character == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (character == ',' && !inQuotes)
            {
                values.Add(new string(current.ToArray()));
                current.Clear();
                continue;
            }

            current.Add(character);
        }

        values.Add(new string(current.ToArray()));
        return values;
    }

    private static string GetValue(IReadOnlyDictionary<string, string> record, string key)
    {
        return record.TryGetValue(key, out var value) ? value : string.Empty;
    }

    private static DateTime? ParseDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("N/A", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out var currentCultureDate))
        {
            return currentCultureDate;
        }

        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var invariantDate))
        {
            return invariantDate;
        }

        return null;
    }
}
