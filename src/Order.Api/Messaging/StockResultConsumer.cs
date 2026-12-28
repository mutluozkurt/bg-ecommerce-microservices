using System.Text.Json;
using OrderApi.Data.Entities;
using OrderApi.Services;
using Shared.Messages;
using Shared.Messaging;

namespace OrderApi.Messaging;

// Stok sonucunu dinler ve siparişi onaylar veya iptal eder.
public class StockResultConsumer(
    RabbitMqConnection connection,
    RetrySettings retrySettings,
    IServiceScopeFactory scopeFactory,
    ILogger<StockResultConsumer> logger)
    : RabbitMqConsumer(connection, retrySettings, logger)
{
    protected override string Queue => RabbitMqTopology.StockResultQueue;

    protected override async Task HandleAsync(string? messageType, byte[] body, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<OrderService>();

        switch (messageType)
        {
            case nameof(StockDecreased):
                var decreased = JsonSerializer.Deserialize<StockDecreased>(body)!;
                await service.CompleteAsync(
                    decreased.OrderId, OrderStatus.Confirmed, null, decreased.CorrelationId, cancellationToken);
                break;

            case nameof(StockRejected):
                var rejected = JsonSerializer.Deserialize<StockRejected>(body)!;
                await service.CompleteAsync(
                    rejected.OrderId, OrderStatus.Cancelled, rejected.Reason, rejected.CorrelationId, cancellationToken);
                break;

            default:
                throw new PermanentMessageException($"Unknown message type: {messageType}");
        }
    }
}
