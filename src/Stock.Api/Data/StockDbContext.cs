using Microsoft.EntityFrameworkCore;
using StockApi.Data.Entities;

namespace StockApi.Data;

public class StockDbContext(DbContextOptions<StockDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockOperation> StockOperations => Set<StockOperation>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(product =>
        {
            // Son güvence: kodda hata olsa bile veritabanı eksi stoğa izin vermez.
            product.ToTable("products", table =>
                table.HasCheckConstraint("CK_products_StockQuantity", "\"StockQuantity\" >= 0"));
            product.Property(p => p.Id).ValueGeneratedNever();
            product.Property(p => p.Name).HasMaxLength(200);

            product.HasData(
                new Product { Id = 1, Name = "Keyboard", StockQuantity = 100 },
                new Product { Id = 2, Name = "Mouse", StockQuantity = 100 },
                new Product { Id = 3, Name = "Monitor", StockQuantity = 50 },
                new Product { Id = 4, Name = "Headphones", StockQuantity = 1 },
                new Product { Id = 5, Name = "Webcam", StockQuantity = 0 });
        });

        modelBuilder.Entity<StockOperation>(operation =>
        {
            operation.ToTable("stock_operations");
            // Aynı sipariş için ikinci kaydı veritabanı engeller.
            operation.HasKey(o => o.OrderId);
            operation.Property(o => o.OrderId).ValueGeneratedNever();
            operation.Property(o => o.Result).HasConversion<string>().HasMaxLength(20);
            operation.Property(o => o.Reason).HasMaxLength(500);
        });

        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("outbox_messages");
            outbox.Property(m => m.Id).ValueGeneratedNever();
            outbox.Property(m => m.Type).HasMaxLength(100);
            outbox.Property(m => m.RoutingKey).HasMaxLength(100);
            outbox.Property(m => m.Payload).HasColumnType("jsonb");
            outbox.HasIndex(m => m.OccurredAt).HasFilter("\"SentAt\" IS NULL");
        });
    }
}
