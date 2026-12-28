using Microsoft.EntityFrameworkCore;
using NotificationApi.Data.Entities;

namespace NotificationApi.Data;

public class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>(notification =>
        {
            notification.ToTable("notifications");
            notification.Property(n => n.Channel).HasConversion<string>().HasMaxLength(20);
            notification.Property(n => n.Recipient).HasMaxLength(256);
            notification.Property(n => n.Message).HasMaxLength(500);

            // Bir siparişe her kanaldan yalnızca bir bildirim gidebilir.
            notification.HasIndex(n => new { n.OrderId, n.Channel }).IsUnique();
        });
    }
}
