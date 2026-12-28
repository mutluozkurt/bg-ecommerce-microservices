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

    public Task<(List<Order> Orders, Dictionary<OrderStatus, int> Counts)> GetPageAsync(
        int page, int pageSize, CancellationToken cancellationToken) =>
        repository.GetPageAsync(page, pageSize, cancellationToken);

    // Stok sonucu gelince siparişi sonuçlandırır.
    public async Task CompleteAsync(
        Guid orderId, OrderStatus status, string? cancelReason, Guid correlationId, CancellationToken cancellationToken)
    {
        // Durum değişikliği ve OrderCompleted mesajı ya birlikte kaydedilir ya hiç.
        await using var transaction = await repository.BeginTransactionAsync(cancellationToken);

        var completed = await repository.TryCompleteAsync(orderId, status, cancelReason, cancellationToken);

        var order = await repository.GetAsync(orderId, cancellationToken)
            ?? throw new PermanentMessageException($"Order {orderId} was not found.");

        if (!completed)
        {
            // Aynı stok sonucu ikinci kez geldi. Yeni mesaj oluşturma.
            logger.LogInformation("Sipariş zaten sonuçlanmış: {OrderId} {Status}", orderId, order.Status);
            return;
        }

        var message = new OrderCompleted(
            MessageId: Guid.CreateVersion7(),
            CorrelationId: correlationId,
            OccurredAt: DateTime.UtcNow,
            OrderId: orderId,
            Status: status.ToString(),
            Reason: cancelReason,
            CustomerEmail: order.CustomerEmail,
            CustomerPhone: order.CustomerPhone);

        await repository.AddOutboxMessageAsync(
            OutboxMessage.Create(message, RabbitMqTopology.OrderCompletedKey), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Sipariş sonuçlandı: {OrderId} {Status}", orderId, status);
    }
}
