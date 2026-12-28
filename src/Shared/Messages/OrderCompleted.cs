namespace Shared.Messages;

// Status: "Confirmed" veya "Cancelled". İletişim bilgileri bildirim göndermek için taşınır.
public record OrderCompleted(
    Guid MessageId,
    Guid CorrelationId,
    DateTime OccurredAt,
    Guid OrderId,
    string Status,
    string? Reason,
    string CustomerEmail,
    string CustomerPhone)
    : IntegrationMessage(MessageId, CorrelationId, OccurredAt, OrderId);
