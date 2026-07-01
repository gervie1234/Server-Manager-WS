using AspStudio.Models;
using Microsoft.Extensions.Logging;

namespace AspStudio.Services.Monitoring;

public class ProcessCollector : IProcessCollector
{
    private static readonly TimeSpan SampleDuration = TimeSpan.FromMilliseconds(500);
    private readonly ILogger<ProcessCollector> _logger;

    public ProcessCollector(ILogger<ProcessCollector> logger)
    {
        _logger = logger;
    }

    public async Task<IReadOnlyList<ProcessSnapshot>> GetProcessesAsync(string? processName, int? take, bool sortByCpu, CancellationToken cancellationToken = default)
    {
        var initial = CaptureInitialProcesses(processName);

        if (initial.Count == 0)
        {
            return [];
        }

        await Task.Delay(SampleDuration, cancellationToken);

        var snapshots = new List<ProcessSnapshot>(initial.Count);
        var elapsedMilliseconds = SampleDuration.TotalMilliseconds * Math.Max(1, Environment.ProcessorCount);

        foreach (var process in initial)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var current = System.Diagnostics.Process.GetProcessById(process.ProcessId);
                var cpuDelta = current.TotalProcessorTime - process.ProcessorTime;
                var cpuUsage = Math.Max(0, Math.Round(cpuDelta.TotalMilliseconds / elapsedMilliseconds * 100, 2));

                snapshots.Add(new ProcessSnapshot
                {
                    Name = process.Name,
                    ProcessId = process.ProcessId,
                    CpuUsagePercent = cpuUsage,
                    MemoryBytes = SafeRead(() => current.WorkingSet64),
                    ThreadCount = SafeRead(() => current.Threads.Count),
                    HandleCount = SafeRead(() => current.HandleCount),
                    StartTime = SafeReadNullable(() => current.StartTime),
                    RunningTime = SafeReadNullable(() => DateTime.Now - current.StartTime)
                });
            }
            catch (ArgumentException)
            {
                // Process exited between samples.
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Unable to read process {ProcessId}", process.ProcessId);
            }
        }

        IEnumerable<ProcessSnapshot> ordered = sortByCpu
            ? snapshots.OrderByDescending(x => x.CpuUsagePercent).ThenByDescending(x => x.MemoryBytes)
            : snapshots.OrderBy(x => x.Name).ThenBy(x => x.ProcessId);

        if (take.HasValue)
        {
            ordered = ordered.Take(take.Value);
        }

        return ordered.ToList();
    }

    private static List<InitialProcessSample> CaptureInitialProcesses(string? processName)
    {
        var samples = new List<InitialProcessSample>();

        foreach (var process in System.Diagnostics.Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(processName) &&
                        process.ProcessName.IndexOf(processName.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }

                    samples.Add(new InitialProcessSample(
                        process.Id,
                        process.ProcessName,
                        process.TotalProcessorTime));
                }
                catch
                {
                    // Some protected/system processes deny access to CPU time.
                }
            }
        }

        return samples;
    }

    private static T SafeRead<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch
        {
            return default!;
        }
    }

    private static T? SafeReadNullable<T>(Func<T> read) where T : struct
    {
        try
        {
            return read();
        }
        catch
        {
            return null;
        }
    }

    private sealed record InitialProcessSample(int ProcessId, string Name, TimeSpan ProcessorTime);
}
