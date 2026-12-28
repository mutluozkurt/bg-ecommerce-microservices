using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NotificationApi.Data.Entities;
using Npgsql;

namespace NotificationApi.Data;

public class NotificationRepository(NotificationDbContext db)
{
    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        db.Database.BeginTransactionAsync(cancellationToken);

    public Task<bool> ExistsAsync(Guid orderId, NotificationChannel channel, CancellationToken cancellationToken) =>
        db.Notifications.AnyAsync(n => n.OrderId == orderId && n.Channel == channel, cancellationToken);

    // Bu bildirim daha önce kaydedildiyse false döner.
    public async Task<bool> TryAddAsync(Notification notification, CancellationToken cancellationToken)
    {
        db.Notifications.Add(notification);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Takipten çıkar; yoksa sıradaki kanal kaydedilirken bu kayıt yeniden eklenmeye çalışılır.
            db.Entry(notification).State = EntityState.Detached;
            return false;
        }
    }
}
