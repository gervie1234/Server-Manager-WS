using AspStudio.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics.Eventing.Reader;

namespace AspStudio.Services.Monitoring;

public class EventLogCollector : IEventLogCollector
{
    private static readonly string[] DefaultLogs = ["System", "Application"];
    private readonly ILogger<EventLogCollector> _logger;

    public EventLogCollector(ILogger<EventLogCollector> logger)
    {
        _logger = logger;
    }

    public Task<IReadOnlyList<EventLogSnapshot>> GetRecentEventsAsync(DateTime? fromDateUtc, string? severity, string? source, string? logName, int take, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return Task.FromResult<IReadOnlyList<EventLogSnapshot>>([]);
        }

        var logs = string.IsNullOrWhiteSpace(logName)
            ? DefaultLogs
            : DefaultLogs.Where(x => string.Equals(x, logName, StringComparison.OrdinalIgnoreCase)).ToArray();

        var entries = new List<EventLogSnapshot>();

        foreach (var log in logs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReadLog(log, fromDateUtc, severity, source, take, entries);
        }

        return Task.FromResult<IReadOnlyList<EventLogSnapshot>>(entries
            .OrderByDescending(x => x.TimeCreated)
            .Take(take)
            .ToList());
    }

    private void ReadLog(string logName, DateTime? fromDateUtc, string? severity, string? source, int take, List<EventLogSnapshot> entries)
    {
        try
        {
            var query = new EventLogQuery(logName, PathType.LogName, "*[System[(Level=1 or Level=2 or Level=3)]]")
            {
                ReverseDirection = true
            };

            using var reader = new EventLogReader(query);
            for (EventRecord? record = reader.ReadEvent(); record != null && entries.Count < take; record = reader.ReadEvent())
            {
                using (record)
                {
                    var timeUtc = record.TimeCreated?.ToUniversalTime();
                    if (fromDateUtc.HasValue && timeUtc.HasValue && timeUtc.Value < fromDateUtc.Value)
                    {
                        break;
                    }

                    var level = NormalizeSeverity(record.LevelDisplayName, record.Level);
                    if (!string.IsNullOrWhiteSpace(severity) &&
                        !string.Equals(level, severity, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var provider = record.ProviderName ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(source) &&
                        provider.IndexOf(source.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    entries.Add(new EventLogSnapshot
                    {
                        TimeCreated = record.TimeCreated,
                        LogName = logName,
                        Severity = level,
                        Source = provider,
                        EventId = record.Id,
                        Message = SafeFormatMessage(record)
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Unable to read Windows event log {LogName}", logName);
        }
    }

    private static string NormalizeSeverity(string? displayName, byte? level)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        return level switch
        {
            1 => "Critical",
            2 => "Error",
            3 => "Warning",
            _ => "Unknown"
        };
    }

    private static string SafeFormatMessage(EventRecord record)
    {
        try
        {
            return record.FormatDescription() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
