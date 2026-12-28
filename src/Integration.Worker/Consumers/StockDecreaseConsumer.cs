using System.Net.Http.Json;
using System.Text.Json;
using Shared.Messages;
using Shared.Messaging;
using Shared.Web;

namespace IntegrationWorker.Consumers;

// OrderCreated mesajını Stock.Api'ye HTTP isteğine çevirir. İş kararı vermez.
public class StockDecreaseConsumer(
    RabbitMqConnection connection, IHttpClientFactory httpClientFactory, ILogger<StockDecreaseConsumer> logger)
    : RabbitMqConsumer(connection, logger)
{
    public const string HttpClientName = "StockApi";

    protected override string Queue => RabbitMqTopology.StockDecreaseQueue;

    protected override async Task HandleAsync(string? messageType, byte[] body, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Deserialize<OrderCreated>(body)!;

        using var request = new HttpRequestMessage(HttpMethod.Post, "/stock/decrease")
        {
            Content = JsonContent.Create(new { message.OrderId, message.Items })
        };
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, message.CorrelationId.ToString());

        using var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken);

        // Başarısız cevapta hata fırlatır; temel sınıf mesajı dead-letter kuyruğuna aktarır.
        response.EnsureSuccessStatusCode();

        logger.LogInformation("Stok isteği tamamlandı: {OrderId}", message.OrderId);
    }
}
