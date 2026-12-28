using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderApi.Data.Entities;

namespace OrderApi.Data;

public class OrderRepository(OrderDbContext db)
{
    // Tek SaveChanges tek transaction demektir: sipariş ve mesaj ya birlikte yazılır ya hiç.
    public async Task AddAsync(Order order, OutboxMessage message, CancellationToken cancellationToken)
    {
        db.Orders.Add(order);
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<(List<Order> Orders, Dictionary<OrderStatus, int> Counts)> GetPageAsync(
        int page, int pageSize, CancellationToken cancellationToken)
    {
        // Hiç siparişi olmayan durum sonuçta yer almaz.
        var counts = await db.Orders
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, cancellationToken);

        // Zamanı aynı olan siparişlerde sıra Id ile kesinleşir; yoksa bir sipariş iki sayfada çıkabilir.
        var orders = await db.Orders
            .AsNoTracking()
            .Include(o => o.Items.OrderBy(item => item.ProductId))
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (orders, counts);
    }

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        db.Database.BeginTransactionAsync(cancellationToken);

    // Durum yalnızca Pending ise değişir. Sipariş zaten sonuçlandıysa false döner.
    public async Task<bool> TryCompleteAsync(
        Guid id, OrderStatus status, string? cancelReason, CancellationToken cancellationToken)
    {
        var updatedRows = await db.Orders
            .Where(o => o.Id == id && o.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(update => update
                .SetProperty(o => o.Status, status)
                .SetProperty(o => o.CancelReason, cancelReason)
                .SetProperty(o => o.UpdatedAt, DateTime.UtcNow), cancellationToken);

        return updatedRows == 1;
    }

    public async Task AddOutboxMessageAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(cancellationToken);
    }
}
