using System.Text.Json;
using Shared.Messages;

namespace OrderApi.Data.Entities;

// Yayınlanmayı bekleyen veya yayınlanmış mesaj.
public class OutboxMessage
{
    public Guid Id { get; set; }
    public required string Type { get; set; }
    public required string RoutingKey { get; set; }
    public required string Payload { get; set; }
    public Guid CorrelationId { get; set; }
    public DateTime OccurredAt { get; set; }
    public DateTime? SentAt { get; set; } // null = henüz gönderilmedi

    public static OutboxMessage Create<T>(T message, string routingKey) where T : IntegrationMessage =>
        new()
        {
            Id = message.MessageId,
            Type = typeof(T).Name,
            RoutingKey = routingKey,
            Payload = JsonSerializer.Serialize(message),
            CorrelationId = message.CorrelationId,
            OccurredAt = message.OccurredAt
        };
}
