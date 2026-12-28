using Microsoft.EntityFrameworkCore;
using StockApi.Data;
using Testcontainers.PostgreSql;

namespace ECommerce.Tests;

// Testler başlamadan Docker'da gerçek bir PostgreSQL açar, bitince siler.
public class StockDatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public StockDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<StockDbContext>().UseNpgsql(_container.GetConnectionString()).Options);
}
