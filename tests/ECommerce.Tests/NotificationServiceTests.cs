using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NotificationApi.Data;
using NotificationApi.Data.Entities;
using NotificationApi.Endpoints;
using NotificationApi.Senders;
using NotificationApi.Services;

namespace ECommerce.Tests;

public class NotificationServiceTests(NotificationDatabaseFixture database) : IClassFixture<NotificationDatabaseFixture>
{
    private readonly FakeSender _email = new(NotificationChannel.Email);
    private readonly FakeSender _sms = new(NotificationChannel.Sms);

    [Fact]
    public async Task Same_request_twice_sends_each_notification_once()
    {
        var request = CreateRequest();

        await SendAsync(request);
        await SendAsync(request);

        Assert.Equal(1, _email.SentCount);
        Assert.Equal(1, _sms.SentCount);
        Assert.Equal(2, await GetNotificationCountAsync(request.OrderId));
    }

    [Fact]
    public async Task When_sms_fails_retry_sends_only_sms()
    {
        var request = CreateRequest();

        _sms.Fails = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync(request));
        Assert.Equal(1, await GetNotificationCountAsync(request.OrderId)); // yalnızca e-posta kaydı

        _sms.Fails = false;
        await SendAsync(request);

        Assert.Equal(1, _email.SentCount);
        Assert.Equal(1, _sms.SentCount);
        Assert.Equal(2, await GetNotificationCountAsync(request.OrderId));
    }

    private static SendNotificationRequest CreateRequest() =>
        new(Guid.NewGuid(), "Confirmed", "test@example.com", "+905550000000");

    // Her çağrı kendi DbContext'ini kullanır; gerçek uygulamada her HTTP isteği böyledir.
    private async Task SendAsync(SendNotificationRequest request)
    {
        await using var db = database.CreateDbContext();
        var service = new NotificationService(
            new NotificationRepository(db), [_email, _sms], NullLogger<NotificationService>.Instance);
        await service.SendAsync(request, CancellationToken.None);
    }

    private async Task<int> GetNotificationCountAsync(Guid orderId)
    {
        await using var db = database.CreateDbContext();
        return await db.Notifications.CountAsync(n => n.OrderId == orderId);
    }

    // Gerçek gönderim yerine kaç kez gönderildiğini sayar, istenirse hata verir.
    private class FakeSender(NotificationChannel channel) : INotificationSender
    {
        public NotificationChannel Channel => channel;
        public bool Fails { get; set; }
        public int SentCount { get; private set; }

        public Task SendAsync(string recipient, string message, CancellationToken cancellationToken)
        {
            if (Fails)
                throw new InvalidOperationException("Gönderilemedi.");

            SentCount++;
            return Task.CompletedTask;
        }
    }
}
