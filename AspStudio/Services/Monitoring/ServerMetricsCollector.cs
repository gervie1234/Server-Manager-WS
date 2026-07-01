using AspStudio.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.ServiceProcess;

namespace AspStudio.Services.Monitoring;

public class ServerMetricsCollector : IServerMetricsCollector, IDisposable
{
    private readonly IWindowsServiceCollector _serviceCollector;
    private readonly ILogger<ServerMetricsCollector> _logger;
    private readonly PerformanceCounter? _cpuCounter;
    private readonly object _serviceCacheLock = new();
    private DateTime _serviceCountCachedAtUtc = DateTime.MinValue;
    private int _runningServiceCount;
    private bool _disposed;

    public ServerMetricsCollector(IWindowsServiceCollector serviceCollector, ILogger<ServerMetricsCollector> logger)
    {
        _serviceCollector = serviceCollector;
        _logger = logger;

        if (OperatingSystem.IsWindows())
        {
            try
            {
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                _cpuCounter.NextValue();
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Unable to initialize CPU performance counter");
            }
        }
    }

    public async Task<ServerResourceSnapshot> GetSnapshotAsync(MonitoringSetting settings, CancellationToken cancellationToken = default)
    {
        var memory = GetMemoryStatus();
        var disk = GetDiskUsagePercent();
        var watchedServices = SplitWatchedServices(settings.WatchedServices);

        return new ServerResourceSnapshot
        {
            CapturedAtUtc = DateTime.UtcNow,
            CpuUsagePercent = GetCpuUsagePercent(),
            MemoryUsagePercent = memory.UsagePercent,
            DiskUsagePercent = disk,
            TotalMemoryBytes = memory.TotalBytes,
            AvailableMemoryBytes = memory.AvailableBytes,
            Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64),
            RunningProcessCount = GetRunningProcessCount(),
            RunningServiceCount = GetCachedRunningServiceCount(),
            IisStatus = GetQuickIisStatus(),
            WatchedServices = watchedServices.Count == 0
                ? []
                : await _serviceCollector.GetServicesAsync(watchedServices, cancellationToken)
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _cpuCounter?.Dispose();
        _disposed = true;
    }

    private double GetCpuUsagePercent()
    {
        try
        {
            return _cpuCounter == null ? 0 : Math.Round(_cpuCounter.NextValue(), 2);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Unable to read CPU usage");
            return 0;
        }
    }

    private static int GetRunningProcessCount()
    {
        try
        {
            return System.Diagnostics.Process.GetProcesses().Length;
        }
        catch
        {
            return 0;
        }
    }

    private int GetCachedRunningServiceCount()
    {
        lock (_serviceCacheLock)
        {
            if ((DateTime.UtcNow - _serviceCountCachedAtUtc).TotalSeconds < 30)
            {
                return _runningServiceCount;
            }

            _runningServiceCount = GetRunningServiceCount();
            _serviceCountCachedAtUtc = DateTime.UtcNow;
            return _runningServiceCount;
        }
    }

    private static int GetRunningServiceCount()
    {
        if (!OperatingSystem.IsWindows())
        {
            return 0;
        }

        try
        {
            var services = ServiceController.GetServices();
            var running = services.Count(x => x.Status == ServiceControllerStatus.Running);

            foreach (var service in services)
            {
                service.Dispose();
            }

            return running;
        }
        catch
        {
            return 0;
        }
    }

    private static IisStatusSnapshot GetQuickIisStatus()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new IisStatusSnapshot { IsInstalled = false, Status = "Unsupported OS" };
        }

        try
        {
            var services = ServiceController.GetServices();
            try
            {
                var service = services
                    .FirstOrDefault(x => string.Equals(x.ServiceName, "W3SVC", StringComparison.OrdinalIgnoreCase));

                if (service == null)
                {
                    return new IisStatusSnapshot { IsInstalled = false, Status = "Not installed" };
                }

                return new IisStatusSnapshot
                {
                    IsInstalled = true,
                    Status = service.Status.ToString()
                };
            }
            finally
            {
                foreach (var service in services)
                {
                    service.Dispose();
                }
            }
        }
        catch
        {
            return new IisStatusSnapshot { IsInstalled = false, Status = "Unknown" };
        }
    }

    private static double GetDiskUsagePercent()
    {
        try
        {
            var drives = DriveInfo.GetDrives()
                .Where(x => x.DriveType == DriveType.Fixed && x.IsReady)
                .ToList();

            var total = drives.Sum(x => x.TotalSize);
            var free = drives.Sum(x => x.AvailableFreeSpace);

            return total <= 0
                ? 0
                : Math.Round((double)(total - free) / total * 100, 2);
        }
        catch
        {
            return 0;
        }
    }

    private static MemoryStatus GetMemoryStatus()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new MemoryStatus(0, 0);
        }

        try
        {
            var status = new MemoryStatusEx();
            if (!GlobalMemoryStatusEx(status))
            {
                return new MemoryStatus(0, 0);
            }

            return new MemoryStatus((long)status.TotalPhys, (long)status.AvailPhys);
        }
        catch
        {
            return new MemoryStatus(0, 0);
        }
    }

    private static IReadOnlyList<string> SplitWatchedServices(string watchedServices)
    {
        if (string.IsNullOrWhiteSpace(watchedServices))
        {
            return [];
        }

        return watchedServices
            .Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx lpBuffer);

    [StructLayout(LayoutKind.Sequential)]
    private sealed class MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;

        public MemoryStatusEx()
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
        }
    }

    private sealed record MemoryStatus(long TotalBytes, long AvailableBytes)
    {
        public double UsagePercent => TotalBytes <= 0
            ? 0
            : Math.Round((double)(TotalBytes - AvailableBytes) / TotalBytes * 100, 2);
    }
}
