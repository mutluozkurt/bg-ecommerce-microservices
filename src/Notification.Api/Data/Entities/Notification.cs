namespace NotificationApi.Data.Entities;

// Gönderilmiş bir bildirimin kaydı.
public class Notification
{
    public int Id { get; set; }
    public Guid OrderId { get; set; }
    public NotificationChannel Channel { get; set; }
    public required string Recipient { get; set; } // maskeli saklanır
    public required string Message { get; set; }
    public DateTime SentAt { get; set; }
}

public enum NotificationChannel
{
    Email,
    Sms
}
