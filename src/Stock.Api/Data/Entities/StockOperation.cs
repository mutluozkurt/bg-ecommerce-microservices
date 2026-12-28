namespace StockApi.Data.Entities;

// Bir siparişin stok işleminin sonucu. Sipariş başına tek kayıt olabilir (OrderId anahtardır).
public class StockOperation
{
    public Guid OrderId { get; set; }
    public StockResult Result { get; set; }
    public string? Reason { get; set; }
    public DateTime ProcessedAt { get; set; }
}

public enum StockResult
{
    Decreased,
    Rejected
}
