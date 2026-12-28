namespace Shared.Messages;

// Bütün mesajlarda bulunan ortak alanlar.
// Mesaj bir kez oluşturulur; tekrar denemelerde bu değerler değişmez.
public abstract record IntegrationMessage(
    Guid MessageId,
    Guid CorrelationId,
    DateTime OccurredAt,
    Guid OrderId);
