namespace Shared.Messages;

public record StockRejected(
    Guid MessageId,
    Guid CorrelationId,
    DateTime OccurredAt,
    Guid OrderId,
    string Reason)
    : IntegrationMessage(MessageId, CorrelationId, OccurredAt, OrderId);
