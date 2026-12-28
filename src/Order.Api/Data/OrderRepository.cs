using Microsoft.EntityFrameworkCore;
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
}
