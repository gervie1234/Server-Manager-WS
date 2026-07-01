using AspStudio.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.ServiceProcess;
using System.Text.RegularExpressions;

namespace AspStudio.Services.Monitoring;

public partial class IisCollector : IIisCollector
{
    private readonly ILogger<IisCollector> _logger;

    public IisCollector(ILogger<IisCollector> logger)
    {
        _logger = logger;
    }

    public async Task<IisStatusSnapshot> GetIisStatusAsync(CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new IisStatusSnapshot { IsInstalled = false, Status = "Unsupported OS" };
        }

        var services = ServiceController.GetServices();
        var service = services
            .FirstOrDefault(x => string.Equals(x.ServiceName, "W3SVC", StringComparison.OrdinalIgnoreCase));

        if (service == null)
        {
            foreach (var item in services)
            {
                item.Dispose();
            }

            return new IisStatusSnapshot { IsInstalled = false, Status = "Not installed" };
        }

        try
        {
            var snapshot = new IisStatusSnapshot
            {
                IsInstalled = true,
                Status = service.Status.ToString()
            };

            var appCmd = GetAppCmdPath();
            if (string.IsNullOrWhiteSpace(appCmd))
            {
                return snapshot;
            }

            snapshot.Websites = ParseIisItems(await RunAppCmdAsync(appCmd, "list site", cancellationToken), SiteRegex());
            snapshot.ApplicationPools = ParseIisItems(await RunAppCmdAsync(appCmd, "list apppool", cancellationToken), AppPoolRegex());
            snapshot.WorkerProcesses = ParseWorkerProcesses(await RunAppCmdAsync(appCmd, "list wp", cancellationToken));

            return snapshot;
        }
        finally
        {
            foreach (var item in services)
            {
                item.Dispose();
            }
        }
    }

    private async Task<string> RunAppCmdAsync(string appCmdPath, string arguments, CancellationToken cancellationToken)
    {
        try
        {
            using var process = new System.Diagnostics.Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = appCmdPath,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return output;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Unable to execute IIS appcmd with arguments {Arguments}", arguments);
            return string.Empty;
        }
    }

    private static IReadOnlyList<IisItemSnapshot> ParseIisItems(string output, Regex regex)
    {
        return output
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => regex.Match(line))
            .Where(match => match.Success)
            .Select(match => new IisItemSnapshot
            {
                Name = match.Groups["name"].Value,
                Status = match.Groups["status"].Value
            })
            .OrderBy(x => x.Name)
            .ToList();
    }

    private static IReadOnlyList<WorkerProcessSnapshot> ParseWorkerProcesses(string output)
    {
        var workers = new List<WorkerProcessSnapshot>();

        foreach (var line in output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = WorkerRegex().Match(line);
            if (!match.Success || !int.TryParse(match.Groups["pid"].Value, out var pid))
            {
                continue;
            }

            workers.Add(new WorkerProcessSnapshot
            {
                ProcessId = pid,
                ApplicationPool = match.Groups["pool"].Value,
                MemoryBytes = ReadProcessValue(pid, p => p.WorkingSet64),
                StartTime = ReadProcessValue<DateTime?>(pid, p => p.StartTime)
            });
        }

        return workers.OrderBy(x => x.ApplicationPool).ToList();
    }

    private static T ReadProcessValue<T>(int processId, Func<System.Diagnostics.Process, T> read)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            return read(process);
        }
        catch
        {
            return default!;
        }
    }

    private static string? GetAppCmdPath()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "inetsrv", "appcmd.exe");
        return File.Exists(path) ? path : null;
    }

    [GeneratedRegex("^SITE\\s+\"(?<name>.+?)\"\\s+\\(.*state:(?<status>[^,\\)]+).*\\)$", RegexOptions.IgnoreCase)]
    private static partial Regex SiteRegex();

    [GeneratedRegex("^APPPOOL\\s+\"(?<name>.+?)\"\\s+\\(.*state:(?<status>[^,\\)]+).*\\)$", RegexOptions.IgnoreCase)]
    private static partial Regex AppPoolRegex();

    [GeneratedRegex("^WP\\s+\"(?<pid>\\d+)\"\\s+\\(applicationPool:(?<pool>.+?)\\)$", RegexOptions.IgnoreCase)]
    private static partial Regex WorkerRegex();
}
