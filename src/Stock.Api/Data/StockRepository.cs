using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using StockApi.Data.Entities;

namespace StockApi.Data;

public class StockRepository(StockDbContext db)
{
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        db.Database.BeginTransactionAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        db.SaveChangesAsync(cancellationToken);

    public Task<Product?> GetProductAsync(int id, CancellationToken cancellationToken) =>
        db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public Task<StockOperation?> GetOperationAsync(Guid orderId, CancellationToken cancellationToken) =>
        db.StockOperations.AsNoTracking().FirstOrDefaultAsync(o => o.OrderId == orderId, cancellationToken);

    // Sipariş daha önce işlendiyse false döner.
    // Aynı sipariş o anda başka bir istekte işleniyorsa, PostgreSQL onun bitmesini bekletir.
    public async Task<bool> TryAddOperationAsync(StockOperation operation, CancellationToken cancellationToken)
    {
        db.StockOperations.Add(operation);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    // Kontrol ve düşüm tek UPDATE sorgusudur; araya başka bir istek giremez.
    // Stok yetersizse veya ürün yoksa hiçbir satır değişmez ve false döner.
    public async Task<bool> TryDecreaseAsync(int productId, long quantity, CancellationToken cancellationToken)
    {
        var updatedRows = await db.Products
            .Where(p => p.Id == productId && p.StockQuantity >= quantity)
            .ExecuteUpdateAsync(
                update => update.SetProperty(p => p.StockQuantity, p => (int)(p.StockQuantity - quantity)),
                cancellationToken);

        return updatedRows == 1;
    }

    public void AddOutboxMessage(OutboxMessage message) => db.OutboxMessages.Add(message);
}
