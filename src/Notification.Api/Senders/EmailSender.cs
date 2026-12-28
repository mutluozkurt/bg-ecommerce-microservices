using NotificationApi.Data.Entities;

namespace NotificationApi.Senders;

// Gerçek e-posta göndermez, yalnızca log yazar.
public class EmailSender(ILogger<EmailSender> logger) : INotificationSender
{
    public NotificationChannel Channel => NotificationChannel.Email;

    public Task SendAsync(string recipient, string message, CancellationToken cancellationToken)
    {
        logger.LogInformation("E-posta gönderildi: {Recipient} {Message}", Mask.Email(recipient), message);
        return Task.CompletedTask;
    }
}
