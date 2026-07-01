using AspStudio.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System.Diagnostics;
using System.ServiceProcess;

namespace AspStudio.Services.Monitoring;

public class WindowsServiceCollector : IWindowsServiceCollector
{
    private readonly ILogger<WindowsServiceCollector> _logger;

    public WindowsServiceCollector(ILogger<WindowsServiceCollector> logger)
    {
        _logger = logger;
    }

    public async Task<IReadOnlyList<ServiceSnapshot>> GetServicesAsync(CancellationToken cancellationToken = default)
    {
        return await GetServicesAsync([], cancellationToken);
    }

    public async Task<IReadOnlyList<ServiceSnapshot>> GetServicesAsync(IEnumerable<string> serviceNames, CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows())
        {
            return [];
        }

        var requested = serviceNames
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var pidMap = await GetServiceProcessIdsAsync(cancellationToken);
        var snapshots = new List<ServiceSnapshot>();

        try
        {
            foreach (var service in ServiceController.GetServices())
            {
                using (service)
                {
                    if (requested.Count > 0 && !requested.Contains(service.ServiceName))
                    {
                        continue;
                    }

                    pidMap.TryGetValue(service.ServiceName, out var processId);

                    snapshots.Add(new ServiceSnapshot
                    {
                        ServiceName = service.ServiceName,
                        DisplayName = service.DisplayName,
                        Status = service.Status.ToString(),
                        StartupType = GetStartupType(service.ServiceName),
                        RunningTime = GetRunningTime(processId)
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to enumerate Windows services");
        }

        return snapshots
            .OrderBy(x => x.DisplayName)
            .ToList();
    }

    private static TimeSpan? GetRunningTime(int processId)
    {
        if (processId <= 0)
        {
            return null;
        }

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(processId);
            return DateTime.Now - process.StartTime;
        }
        catch
        {
            return null;
        }
    }

    private static string GetStartupType(string serviceName)
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{serviceName}");
            var startValue = key?.GetValue("Start") as int?;
            var delayed = key?.GetValue("DelayedAutoStart") as int?;

            return startValue switch
            {
                0 => "Boot",
                1 => "System",
                2 when delayed == 1 => "Automatic (Delayed)",
                2 => "Automatic",
                3 => "Manual",
                4 => "Disabled",
                _ => "Unknown"
            };
        }
        catch
        {
            return "Unknown";
        }
    }

    private async Task<Dictionary<string, int>> GetServiceProcessIdsAsync(CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var process = new System.Diagnostics.Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = "queryex type= service state= all",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            string? currentService = null;

            foreach (var line in output.Split(Environment.NewLine))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("SERVICE_NAME:", StringComparison.OrdinalIgnoreCase))
                {
                    currentService = trimmed["SERVICE_NAME:".Length..].Trim();
                    continue;
                }

                if (currentService != null && trimmed.StartsWith("PID", StringComparison.OrdinalIgnoreCase))
                {
                    var parts = trimmed.Split(':', 2);
                    if (parts.Length == 2 && int.TryParse(parts[1].Trim(), out var pid))
                    {
                        result[currentService] = pid;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Unable to read service process IDs");
        }

        return result;
    }
}
