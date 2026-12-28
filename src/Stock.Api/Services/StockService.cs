using Shared.Messages;
using Shared.Messaging;
using StockApi.Data;
using StockApi.Data.Entities;
using StockApi.Endpoints;

namespace StockApi.Services;

public class StockService(StockRepository repository, ILogger<StockService> logger)
{
    private const string BeforeDecrease = "before_decrease";

    public Task<Product?> GetProductAsync(int id, CancellationToken cancellationToken) =>
        repository.GetProductAsync(id, cancellationToken);

    public async Task<StockOperation> DecreaseAsync(
        DecreaseStockRequest request, Guid correlationId, CancellationToken cancellationToken)
    {
        // 1. Bu sipariş daha önce işlendiyse aynı sonucu dön.
        var existing = await repository.GetOperationAsync(request.OrderId, cancellationToken);
        if (existing is not null)
            return existing;

        // Buradan sonrası ya tamamen kaydedilir ya hiç.
        await using var transaction = await repository.BeginTransactionAsync(cancellationToken);

        // 2. Siparişi "işlendi" olarak kaydet. Aynı istek aynı anda iki kez geldiyse yalnızca biri geçer.
        var operation = new StockOperation
        {
            OrderId = request.OrderId,
            Result = StockResult.Decreased,
            ProcessedAt = DateTime.UtcNow
        };

        if (!await repository.TryAddOperationAsync(operation, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return (await repository.GetOperationAsync(request.OrderId, cancellationToken))!;
        }

        // 3. Stokları düş. Yetersizlikte yalnızca düşümler geri alınır, işlem kaydı kalır.
        await transaction.CreateSavepointAsync(BeforeDecrease, cancellationToken);

        var unavailableProductId = await DecreaseItemsAsync(request.Items, cancellationToken);
        if (unavailableProductId is not null)
        {
            await transaction.RollbackToSavepointAsync(BeforeDecrease, cancellationToken);
            operation.Result = StockResult.Rejected;
            operation.Reason = $"Product {unavailableProductId} is not available in the requested quantity.";
        }

        // 4. Sonuç mesajını kaydet ve hepsini birlikte onayla.
        repository.AddOutboxMessage(CreateResultMessage(operation, correlationId));
        await repository.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Stok işlemi tamamlandı: {OrderId} {Result}", operation.OrderId, operation.Result);
        return operation;
    }

    // Stoğu yetmeyen ilk ürünün numarasını döner; hepsi düştüyse null.
    private async Task<int?> DecreaseItemsAsync(List<StockItemRequest> items, CancellationToken cancellationToken)
    {
        // Aynı ürünün adetleri birleştirilir.
        // Herkes ürünleri aynı sırayla kilitlesin diye ProductId'ye göre sıralanır (deadlock olmasın).
        var products = items
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(i => (long)i.Quantity) })
            .OrderBy(p => p.ProductId);

        foreach (var product in products)
        {
            if (!await repository.TryDecreaseAsync(product.ProductId, product.Quantity, cancellationToken))
                return product.ProductId;
        }

        return null;
    }

    private static OutboxMessage CreateResultMessage(StockOperation operation, Guid correlationId)
    {
        var messageId = Guid.CreateVersion7();

        return operation.Result == StockResult.Decreased
            ? OutboxMessage.Create(
                new StockDecreased(messageId, correlationId, operation.ProcessedAt, operation.OrderId),
                RabbitMqTopology.StockDecreasedKey)
            : OutboxMessage.Create(
                new StockRejected(messageId, correlationId, operation.ProcessedAt, operation.OrderId, operation.Reason!),
                RabbitMqTopology.StockRejectedKey);
    }
}
