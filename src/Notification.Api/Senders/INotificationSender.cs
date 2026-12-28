using NotificationApi.Data.Entities;

namespace NotificationApi.Senders;

// Gerçek e-posta veya SMS sağlayıcısı eklenince yalnızca bu arayüzün yeni bir sınıfı yazılır.
public interface INotificationSender
{
    NotificationChannel Channel { get; }

    Task SendAsync(string recipient, string message, CancellationToken cancellationToken);
}
