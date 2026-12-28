using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Serilog.Context;

namespace Shared.Messaging;

// Kuyruk dinleyen sınıfların ortak davranışı: mesajı al, işle, ack ver.
// Alt sınıflar yalnızca hangi kuyruğu dinlediğini ve mesajla ne yapacağını yazar.
public abstract class RabbitMqConsumer(RabbitMqConnection connection, ILogger logger) : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    protected abstract string Queue { get; }

    // Hata fırlatırsa mesaj işlenememiş sayılır.
    protected abstract Task HandleAsync(string? messageType, byte[] body, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // RabbitMQ henüz açılmadıysa açılana kadar dene.
        // Dinlemeye başladıktan sonraki kopmalarda RabbitMQ.Client kendisi yeniden bağlanır.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await StartConsumingAsync(stoppingToken);
                logger.LogInformation("Kuyruk dinleniyor: {Queue}", Queue);
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Kuyruk dinlenemedi, tekrar denenecek: {Queue}", Queue);
                await Task.Delay(ReconnectDelay, stoppingToken);
            }
        }
    }

    private async Task StartConsumingAsync(CancellationToken cancellationToken)
    {
        // Dead-letter'a aktarırken de RabbitMQ'nun onayını beklemek için confirm açık.
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);

        var rabbit = await connection.GetAsync(cancellationToken);
        var channel = await rabbit.CreateChannelAsync(channelOptions, cancellationToken);

        // Ack bekleyen en fazla 10 mesaj al; kalanlar kuyrukta dursun.
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => ProcessAsync(channel, delivery, cancellationToken);

        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer, cancellationToken);
    }

    private async Task ProcessAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        var properties = delivery.BasicProperties;
        var body = delivery.Body.ToArray();

        using (LogContext.PushProperty("CorrelationId", properties.CorrelationId))
        {
            try
            {
                // Mesaj türü routing key'den değil Type'tan okunur; kuyruklar arasında taşınınca routing key değişir.
                await HandleAsync(properties.Type, body, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Mesaj işlenemedi, dead-letter kuyruğuna aktarılıyor: {Queue} {MessageId}",
                    Queue, properties.MessageId);
                await MoveToDeadLetterAsync(channel, properties, body, exception.Message, cancellationToken);
            }

            // Buraya yalnızca mesaj işlendiyse veya dead-letter'a güvenle yazıldıysa gelinir.
            // Öncesinde çökersek ack gitmez ve RabbitMQ mesajı yeniden teslim eder.
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
    }

    private async Task MoveToDeadLetterAsync(
        IChannel channel, IReadOnlyBasicProperties original, byte[] body, string error, CancellationToken cancellationToken)
    {
        // MessageId, CorrelationId ve Type aynen korunur; yalnızca hata nedeni eklenir.
        var properties = new BasicProperties(original)
        {
            Headers = new Dictionary<string, object?> { ["x-error"] = error }
        };

        // Boş exchange adı RabbitMQ'nun hazır exchange'idir: mesajı doğrudan adı verilen kuyruğa bırakır.
        await channel.BasicPublishAsync(
            exchange: "", RabbitMqTopology.DeadLetterQueueOf(Queue), mandatory: true, properties, body, cancellationToken);
    }
}
