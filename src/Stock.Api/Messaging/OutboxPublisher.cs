using System.Text;
using Microsoft.EntityFrameworkCore;
using StockApi.Data;
using StockApi.Data.Entities;
using RabbitMQ.Client;
using Shared.Messaging;

namespace StockApi.Messaging;

// Arka planda sürekli çalışır: outbox'ta bekleyen mesajları RabbitMQ'ya yayınlar.
public class OutboxPublisher(
    IServiceScopeFactory scopeFactory, RabbitMqConnection connection, ILogger<OutboxPublisher> logger)
    : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                // RabbitMQ veya veritabanı kapalı olabilir. Kayıtlar yerinde durur, sonraki turda denenir.
                logger.LogWarning(exception, "Outbox yayınlanamadı, tekrar denenecek");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task PublishPendingAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StockDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // FOR UPDATE: seçilen satırları transaction bitene kadar kilitler.
        // SKIP LOCKED: başka bir kopyanın kilitlediği satırları beklemeden atlar.
        var messages = await db.OutboxMessages
            .FromSql($"""
                SELECT * FROM outbox_messages
                WHERE "SentAt" IS NULL
                ORDER BY "OccurredAt"
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
            return;

        // Bu ayarlarla BasicPublishAsync, RabbitMQ onaylayana kadar bekler; onay gelmezse hata fırlatır.
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

        var rabbit = await connection.GetAsync(cancellationToken);
        await using var channel = await rabbit.CreateChannelAsync(channelOptions, cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                await PublishAsync(channel, message, cancellationToken);
                message.SentAt = DateTime.UtcNow;
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Bir mesajın hatası diğerlerini durdurmasın. SentAt null kaldığı için tekrar denenir.
                logger.LogError(exception, "Mesaj yayınlanamadı: {MessageId}", message.Id);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task PublishAsync(IChannel channel, OutboxMessage message, CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            MessageId = message.Id.ToString(),
            CorrelationId = message.CorrelationId.ToString(),
            Type = message.Type,
            ContentType = "application/json",
            Persistent = true
        };

        // mandatory: mesajın gideceği kuyruk yoksa sessizce silinmez, hata döner.
        await channel.BasicPublishAsync(
            RabbitMqTopology.Exchange,
            message.RoutingKey,
            mandatory: true,
            properties,
            Encoding.UTF8.GetBytes(message.Payload),
            cancellationToken);

        logger.LogInformation("Mesaj yayınlandı: {MessageType} {MessageId} {CorrelationId}",
            message.Type, message.Id, message.CorrelationId);
    }
}
