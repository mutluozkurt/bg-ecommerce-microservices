using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using Testcontainers.PostgreSql;

namespace ECommerce.Tests;

// Testler başlamadan Docker'da gerçek bir PostgreSQL açar, bitince siler.
public class OrderDatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public OrderDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<OrderDbContext>().UseNpgsql(_container.GetConnectionString()).Options);
}
