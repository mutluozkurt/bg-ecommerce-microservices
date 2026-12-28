using System.Text.Json;
using Shared.Messages;
using Shared.Messaging;

namespace IntegrationWorker.Consumers;

// OrderCompleted mesajını Notification.Api'ye HTTP isteğine çevirir. İş kararı vermez.
public class NotificationConsumer(
    RabbitMqConnection connection,
    RetrySettings retrySettings,
    IHttpClientFactory httpClientFactory,
    ILogger<NotificationConsumer> logger)
    : RabbitMqConsumer(connection, retrySettings, logger)
{
    public const string HttpClientName = "NotificationApi";

    protected override string Queue => RabbitMqTopology.NotificationQueue;

    protected override async Task HandleAsync(string? messageType, byte[] body, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Deserialize<OrderCompleted>(body)!;

        using var client = httpClientFactory.CreateClient(HttpClientName);
        await client.PostWithCorrelationIdAsync(
            "/notifications",
            new { message.OrderId, message.Status, Email = message.CustomerEmail, Phone = message.CustomerPhone },
            message.CorrelationId,
            cancellationToken);

        logger.LogInformation("Bildirim isteği tamamlandı: {OrderId}", message.OrderId);
    }
}
