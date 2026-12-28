using OrderApi.Data;
using OrderApi.Data.Entities;
using OrderApi.Endpoints;
using Shared.Messages;
using Shared.Messaging;

namespace OrderApi.Services;

public class OrderService(OrderRepository repository, ILogger<OrderService> logger)
{
    public async Task<Order> CreateAsync(
        CreateOrderRequest request, Guid correlationId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var order = new Order
        {
            Id = Guid.CreateVersion7(),
            CustomerEmail = request.CustomerEmail,
            CustomerPhone = request.CustomerPhone,
            Status = OrderStatus.Pending,
            CreatedAt = now,
            Items = request.Items
                .Select(i => new OrderItem { ProductId = i.ProductId, Quantity = i.Quantity })
                .ToList()
        };

        var message = new OrderCreated(
            MessageId: Guid.CreateVersion7(),
            CorrelationId: correlationId,
            OccurredAt: now,
            OrderId: order.Id,
            Items: request.Items.Select(i => new OrderCreatedItem(i.ProductId, i.Quantity)).ToList());

        // Mesaj burada yayınlanmaz, yalnızca kaydedilir. Yayını OutboxPublisher yapar.
        await repository.AddAsync(
            order, OutboxMessage.Create(message, RabbitMqTopology.OrderCreatedKey), cancellationToken);

        logger.LogInformation("Sipariş alındı: {OrderId}", order.Id);
        return order;
    }

    public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        repository.GetAsync(id, cancellationToken);
}
