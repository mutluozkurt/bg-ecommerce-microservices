using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OrderApi.Data;
using OrderApi.Data.Entities;
using OrderApi.Services;

namespace ECommerce.Tests;

public class OrderServiceTests(OrderDatabaseFixture database) : IClassFixture<OrderDatabaseFixture>
{
    [Fact]
    public async Task Same_stock_result_twice_completes_order_once()
    {
        var orderId = await AddPendingOrderAsync();

        await CompleteAsync(orderId, OrderStatus.Confirmed);
        await CompleteAsync(orderId, OrderStatus.Confirmed);

        await using var db = database.CreateDbContext();
        var order = await db.Orders.SingleAsync(o => o.Id == orderId);
        var message = Assert.Single(await db.OutboxMessages.ToListAsync());

        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal("OrderCompleted", message.Type);
    }

    // Her çağrı kendi DbContext'ini kullanır; gerçek uygulamada her mesaj böyle işlenir.
    private async Task CompleteAsync(Guid orderId, OrderStatus status)
    {
        await using var db = database.CreateDbContext();
        var service = new OrderService(new OrderRepository(db), NullLogger<OrderService>.Instance);
        await service.CompleteAsync(
            orderId, status, cancelReason: null, correlationId: Guid.NewGuid(), CancellationToken.None);
    }

    private async Task<Guid> AddPendingOrderAsync()
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerEmail = "test@example.com",
            CustomerPhone = "+905550000000",
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        await using var db = database.CreateDbContext();
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }
}
