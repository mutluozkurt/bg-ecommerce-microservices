using Microsoft.EntityFrameworkCore;
using NotificationApi.Data;
using Testcontainers.PostgreSql;

namespace ECommerce.Tests;

// Testler başlamadan Docker'da gerçek bir PostgreSQL açar, bitince siler.
public class NotificationDatabaseFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public NotificationDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<NotificationDbContext>().UseNpgsql(_container.GetConnectionString()).Options);
}
