using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StockApi.Data;
using StockApi.Data.Entities;
using StockApi.Endpoints;
using StockApi.Services;

namespace ECommerce.Tests;

public class StockServiceTests(StockDatabaseFixture database) : IClassFixture<StockDatabaseFixture>
{
    [Fact]
    public async Task Same_request_twice_decreases_stock_once()
    {
        await AddProductAsync(id: 101, stock: 10);
        var request = new DecreaseStockRequest(Guid.NewGuid(), [new(101, 3)]);

        var first = await DecreaseAsync(request);
        var second = await DecreaseAsync(request);

        Assert.Equal(StockResult.Decreased, first.Result);
        Assert.Equal(StockResult.Decreased, second.Result);
        Assert.Equal(7, await GetStockAsync(101));
        Assert.Equal(["StockDecreased"], await GetMessageTypesAsync(request.OrderId));
    }

    [Fact]
    public async Task Last_product_cannot_be_sold_to_two_orders_at_the_same_time()
    {
        await AddProductAsync(id: 201, stock: 1);

        var results = await Task.WhenAll(
            DecreaseAsync(new DecreaseStockRequest(Guid.NewGuid(), [new(201, 1)])),
            DecreaseAsync(new DecreaseStockRequest(Guid.NewGuid(), [new(201, 1)])));

        Assert.Single(results, r => r.Result == StockResult.Decreased);
        Assert.Single(results, r => r.Result == StockResult.Rejected);
        Assert.Equal(0, await GetStockAsync(201));
    }

    [Fact]
    public async Task When_one_product_is_insufficient_nothing_decreases_but_StockRejected_is_saved()
    {
        await AddProductAsync(id: 301, stock: 10);
        await AddProductAsync(id: 302, stock: 1);
        var request = new DecreaseStockRequest(Guid.NewGuid(), [new(301, 2), new(302, 5)]);

        var operation = await DecreaseAsync(request);

        Assert.Equal(StockResult.Rejected, operation.Result);
        Assert.Equal(10, await GetStockAsync(301));
        Assert.Equal(1, await GetStockAsync(302));
        Assert.Equal(["StockRejected"], await GetMessageTypesAsync(request.OrderId));
    }

    // Her çağrı kendi DbContext'ini kullanır; gerçek uygulamada her HTTP isteği böyledir.
    private async Task<StockOperation> DecreaseAsync(DecreaseStockRequest request)
    {
        await using var db = database.CreateDbContext();
        var service = new StockService(new StockRepository(db), NullLogger<StockService>.Instance);
        return await service.DecreaseAsync(request, correlationId: Guid.NewGuid(), CancellationToken.None);
    }

    private async Task AddProductAsync(int id, int stock)
    {
        await using var db = database.CreateDbContext();
        db.Products.Add(new Product { Id = id, Name = $"Product {id}", StockQuantity = stock });
        await db.SaveChangesAsync();
    }

    private async Task<int> GetStockAsync(int productId)
    {
        await using var db = database.CreateDbContext();
        return (await db.Products.SingleAsync(p => p.Id == productId)).StockQuantity;
    }

    private async Task<List<string>> GetMessageTypesAsync(Guid orderId)
    {
        await using var db = database.CreateDbContext();
        var messages = await db.OutboxMessages.ToListAsync();
        return messages.Where(m => m.Payload.Contains(orderId.ToString())).Select(m => m.Type).ToList();
    }
}
