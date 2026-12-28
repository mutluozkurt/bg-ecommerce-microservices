using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Serilog.Context;

namespace Shared.Messaging;

// Kuyruk dinleyen sınıfların ortak davranışı: mesajı al, işle, ack ver.
// Alt sınıflar yalnızca hangi kuyruğu dinlediğini ve mesajla ne yapacağını yazar.
public abstract class RabbitMqConsumer(
    RabbitMqConnection connection, RetrySettings retrySettings, ILogger logger) : BackgroundService
{
    private const string RetryCountHeader = "x-retry-count";
    private const string ErrorHeader = "x-error";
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
        // Retry ve dead-letter kuyruğuna aktarırken de RabbitMQ'nun onayını beklemek için confirm açık.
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
                await MoveToRetryOrDeadLetterAsync(channel, properties, body, exception, cancellationToken);
            }

            // Buraya yalnızca mesaj işlendiyse veya retry/dead-letter kuyruğuna güvenle yazıldıysa gelinir.
            // Öncesinde çökersek ack gitmez ve RabbitMQ mesajı yeniden teslim eder.
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
    }

    private async Task MoveToRetryOrDeadLetterAsync(
        IChannel channel, IReadOnlyBasicProperties original, byte[] body, Exception exception, CancellationToken cancellationToken)
    {
        // MessageId, CorrelationId ve Type aynen korunur.
        var properties = new BasicProperties(original);
        var retryCount = GetRetryCount(original);
        var isPermanent = exception is PermanentMessageException or JsonException;

        if (!isPermanent && retryCount < retrySettings.MaxRetries)
        {
            logger.LogWarning(exception, "Mesaj işlenemedi, {DelaySeconds} sn sonra tekrar denenecek: {Queue} {MessageId} {RetryCount}",
                retrySettings.DelaySeconds, Queue, original.MessageId, retryCount + 1);

            properties.Headers = new Dictionary<string, object?> { [RetryCountHeader] = retryCount + 1 };
            properties.Expiration = (retrySettings.DelaySeconds * 1000).ToString(); // milisaniye
            await PublishToQueueAsync(channel, RabbitMqTopology.RetryQueueOf(Queue), properties, body, cancellationToken);
            return;
        }

        logger.LogError(exception, "Mesaj işlenemedi, dead-letter kuyruğuna aktarılıyor: {Queue} {MessageId}",
            Queue, original.MessageId);

        // Deneme sayısı bilerek taşınmaz: mesaj elle geri alınırsa denemeler baştan başlasın.
        properties.Headers = new Dictionary<string, object?> { [ErrorHeader] = exception.Message };
        await PublishToQueueAsync(channel, RabbitMqTopology.DeadLetterQueueOf(Queue), properties, body, cancellationToken);
    }

    private static int GetRetryCount(IReadOnlyBasicProperties properties) =>
        properties.Headers?.TryGetValue(RetryCountHeader, out var value) == true && value is int count ? count : 0;

    // Boş exchange adı RabbitMQ'nun hazır exchange'idir: mesajı doğrudan adı verilen kuyruğa bırakır.
    private static async Task PublishToQueueAsync(
        IChannel channel, string queue, BasicProperties properties, byte[] body, CancellationToken cancellationToken) =>
        await channel.BasicPublishAsync(
            exchange: "", queue, mandatory: true, properties, body, cancellationToken);
}
