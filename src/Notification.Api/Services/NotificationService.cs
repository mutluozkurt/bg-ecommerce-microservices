using NotificationApi.Data;
using NotificationApi.Data.Entities;
using NotificationApi.Endpoints;
using NotificationApi.Senders;

namespace NotificationApi.Services;

public class NotificationService(
    NotificationRepository repository, IEnumerable<INotificationSender> senders, ILogger<NotificationService> logger)
{
    public async Task SendAsync(SendNotificationRequest request, CancellationToken cancellationToken)
    {
        var message = request.Status == "Confirmed"
            ? "Siparişiniz onaylandı."
            : "Siparişiniz stok yetersizliği nedeniyle iptal edildi.";

        // Her kanal ayrı transaction'dır: e-posta gidip SMS başarısız olursa,
        // tekrar denemede e-posta atlanır ve yalnızca SMS gönderilir.
        foreach (var sender in senders)
            await SendOnceAsync(sender, request, message, cancellationToken);
    }

    private async Task SendOnceAsync(
        INotificationSender sender, SendNotificationRequest request, string message, CancellationToken cancellationToken)
    {
        if (await repository.ExistsAsync(request.OrderId, sender.Channel, cancellationToken))
        {
            logger.LogInformation("Bildirim zaten gönderilmiş: {OrderId} {Channel}", request.OrderId, sender.Channel);
            return;
        }

        var (recipient, maskedRecipient) = sender.Channel == NotificationChannel.Email
            ? (request.Email, Mask.Email(request.Email))
            : (request.Phone, Mask.Phone(request.Phone));

        // Önce kaydet, sonra gönder, en son onayla.
        // Gönderim hata verirse kayıt da geri alınır ve bildirim yeniden denenebilir.
        await using var transaction = await repository.BeginTransactionAsync(cancellationToken);

        var added = await repository.TryAddAsync(new Notification
        {
            OrderId = request.OrderId,
            Channel = sender.Channel,
            Recipient = maskedRecipient,
            Message = message,
            SentAt = DateTime.UtcNow
        }, cancellationToken);

        // Aynı istek aynı anda iki kez geldiyse yalnızca biri buradan geçer.
        if (!added)
            return;

        await sender.SendAsync(recipient, message, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
