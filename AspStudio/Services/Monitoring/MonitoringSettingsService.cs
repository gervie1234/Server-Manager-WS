using AspStudio.Models;
using AspStudio.Options;
using AspStudio.Repositories;
using Microsoft.Extensions.Options;

namespace AspStudio.Services.Monitoring;

public class MonitoringSettingsService : IMonitoringSettingsService
{
    private readonly MonitoringOptions _monitoringOptions;
    private readonly TelegramOptions _telegramOptions;
    private readonly IMonitoringRepository _repository;

    public MonitoringSettingsService(
        IOptions<MonitoringOptions> monitoringOptions,
        IOptions<TelegramOptions> telegramOptions,
        IMonitoringRepository repository)
    {
        _monitoringOptions = monitoringOptions.Value;
        _telegramOptions = telegramOptions.Value;
        _repository = repository;
    }

    public async Task<MonitoringSetting> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _repository.GetSettingsAsync(cancellationToken);
        if (settings != null)
        {
            return settings;
        }

        settings = CreateDefaultSettings();
        await _repository.SaveSettingsAsync(settings, cancellationToken);
        return settings;
    }

    public async Task SaveSettingsAsync(MonitoringSettingsViewModel model, CancellationToken cancellationToken = default)
    {
        var settings = new MonitoringSetting
        {
            MonitoringIntervalSeconds = model.MonitoringIntervalSeconds,
            DashboardRefreshIntervalSeconds = model.DashboardRefreshIntervalSeconds,
            PerformanceHistoryIntervalSeconds = model.PerformanceHistoryIntervalSeconds,
            CpuThresholdPercent = model.CpuThresholdPercent,
            MemoryThresholdPercent = model.MemoryThresholdPercent,
            DiskThresholdPercent = model.DiskThresholdPercent,
            CriticalCpuThresholdPercent = model.CriticalCpuThresholdPercent,
            AlertPersistenceSeconds = model.AlertPersistenceSeconds,
            HistoryRetentionDays = model.HistoryRetentionDays,
            TopProcessSampleSize = model.TopProcessSampleSize,
            DiagnosticProcessSampleSize = model.DiagnosticProcessSampleSize,
            EventLogLookbackMinutes = model.EventLogLookbackMinutes,
            WatchedServices = NormalizeWatchedServices(model.WatchedServices),
            TelegramEnabled = model.TelegramEnabled,
            TelegramBotToken = model.TelegramBotToken?.Trim() ?? string.Empty,
            TelegramChatId = model.TelegramChatId?.Trim() ?? string.Empty
        };

        await _repository.SaveSettingsAsync(settings, cancellationToken);
    }

    private MonitoringSetting CreateDefaultSettings()
    {
        return new MonitoringSetting
        {
            MonitoringIntervalSeconds = _monitoringOptions.MonitoringIntervalSeconds,
            DashboardRefreshIntervalSeconds = _monitoringOptions.DashboardRefreshIntervalSeconds,
            PerformanceHistoryIntervalSeconds = _monitoringOptions.PerformanceHistoryIntervalSeconds,
            CpuThresholdPercent = _monitoringOptions.CpuThresholdPercent,
            MemoryThresholdPercent = _monitoringOptions.MemoryThresholdPercent,
            DiskThresholdPercent = _monitoringOptions.DiskThresholdPercent,
            CriticalCpuThresholdPercent = _monitoringOptions.CriticalCpuThresholdPercent,
            AlertPersistenceSeconds = _monitoringOptions.AlertPersistenceSeconds,
            HistoryRetentionDays = _monitoringOptions.HistoryRetentionDays,
            TopProcessSampleSize = _monitoringOptions.TopProcessSampleSize,
            DiagnosticProcessSampleSize = _monitoringOptions.DiagnosticProcessSampleSize,
            EventLogLookbackMinutes = _monitoringOptions.EventLogLookbackMinutes,
            WatchedServices = NormalizeWatchedServices(string.Join(Environment.NewLine, _monitoringOptions.WatchedServices)),
            TelegramEnabled = _telegramOptions.Enabled,
            TelegramBotToken = _telegramOptions.BotToken,
            TelegramChatId = _telegramOptions.ChatId
        };
    }

    private static string NormalizeWatchedServices(string? services)
    {
        if (string.IsNullOrWhiteSpace(services))
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, services
            .Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x));
    }
}
