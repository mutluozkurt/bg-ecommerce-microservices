namespace Shared.Messages;

public record OrderCreated(
    Guid MessageId,
    Guid CorrelationId,
    DateTime OccurredAt,
    Guid OrderId,
    List<OrderCreatedItem> Items)
    : IntegrationMessage(MessageId, CorrelationId, OccurredAt, OrderId);

public record OrderCreatedItem(int ProductId, int Quantity);
