using System.Text.Json;
using Shared.Messages;
using Shared.Messaging;

namespace IntegrationWorker.Consumers;

// OrderCreated mesajını Stock.Api'ye HTTP isteğine çevirir. İş kararı vermez.
public class StockDecreaseConsumer(
    RabbitMqConnection connection,
    RetrySettings retrySettings,
    IHttpClientFactory httpClientFactory,
    ILogger<StockDecreaseConsumer> logger)
    : RabbitMqConsumer(connection, retrySettings, logger)
{
    public const string HttpClientName = "StockApi";

    protected override string Queue => RabbitMqTopology.StockDecreaseQueue;

    protected override async Task HandleAsync(string? messageType, byte[] body, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Deserialize<OrderCreated>(body)!;

        using var client = httpClientFactory.CreateClient(HttpClientName);
        await client.PostWithCorrelationIdAsync(
            "/stock/decrease", new { message.OrderId, message.Items }, message.CorrelationId, cancellationToken);

        logger.LogInformation("Stok isteği tamamlandı: {OrderId}", message.OrderId);
    }
}
