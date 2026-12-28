using NotificationApi.Data.Entities;

namespace NotificationApi.Senders;

// Gerçek SMS göndermez, yalnızca log yazar.
public class SmsSender(ILogger<SmsSender> logger) : INotificationSender
{
    public NotificationChannel Channel => NotificationChannel.Sms;

    public Task SendAsync(string recipient, string message, CancellationToken cancellationToken)
    {
        logger.LogInformation("SMS gönderildi: {Recipient} {Message}", Mask.Phone(recipient), message);
        return Task.CompletedTask;
    }
}
