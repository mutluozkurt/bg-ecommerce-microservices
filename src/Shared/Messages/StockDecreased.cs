namespace Shared.Messages;

public record StockDecreased(
    Guid MessageId,
    Guid CorrelationId,
    DateTime OccurredAt,
    Guid OrderId)
    : IntegrationMessage(MessageId, CorrelationId, OccurredAt, OrderId);
