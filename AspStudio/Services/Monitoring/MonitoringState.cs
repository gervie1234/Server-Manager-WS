using AspStudio.Models;

namespace AspStudio.Services.Monitoring;

public class MonitoringState : IMonitoringState
{
    private readonly object _lock = new();
    private ServerResourceSnapshot? _currentSnapshot;

    public ServerResourceSnapshot? CurrentSnapshot
    {
        get
        {
            lock (_lock)
            {
                return _currentSnapshot;
            }
        }
    }

    public void SetSnapshot(ServerResourceSnapshot snapshot)
    {
        lock (_lock)
        {
            _currentSnapshot = snapshot;
        }
    }
}
