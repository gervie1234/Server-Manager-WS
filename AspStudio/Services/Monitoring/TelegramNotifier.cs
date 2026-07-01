using AspStudio.Models;
using Microsoft.Extensions.Logging;

namespace AspStudio.Services.Monitoring;

public class TelegramNotifier : ITelegramNotifier
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<TelegramNotifier> _logger;

    public TelegramNotifier(IHttpClientFactory httpClientFactory, ILogger<TelegramNotifier> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task SendAsync(MonitoringSetting settings, string message, CancellationToken cancellationToken = default)
    {
        if (!settings.TelegramEnabled ||
            string.IsNullOrWhiteSpace(settings.TelegramBotToken) ||
            string.IsNullOrWhiteSpace(settings.TelegramChatId))
        {
            return;
        }

        try
        {
            var client = _httpClientFactory.CreateClient("Telegram");
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["chat_id"] = settings.TelegramChatId,
                ["text"] = message,
                ["parse_mode"] = "HTML"
            });

            var endpoint = $"bot{settings.TelegramBotToken}/sendMessage";
            var response = await client.PostAsync(endpoint, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Telegram notification failed with status {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to send Telegram notification");
        }
    }
}
