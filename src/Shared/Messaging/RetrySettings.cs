namespace Shared.Messaging;

// appsettings.json içindeki "Retry" bölümü.
public class RetrySettings
{
    public int MaxRetries { get; set; }   // ilk teslimden sonraki tekrar sayısı
    public int DelaySeconds { get; set; } // tekrarlar arasındaki bekleme
}
