using RabbitMQ.Client;

namespace Shared.Messaging;

// Exchange, kuyruk ve routing key'lerin tek tanım yeri.
public static class RabbitMqTopology
{
    public const string Exchange = "ecommerce.events";

    public const string StockDecreaseQueue = "stock.decrease";
    public const string StockResultQueue = "order.stock-result";
    public const string NotificationQueue = "notification.send";

    public const string OrderCreatedKey = "order.created";
    public const string StockDecreasedKey = "stock.decreased";
    public const string StockRejectedKey = "stock.rejected";
    public const string OrderCompletedKey = "order.completed";

    // Tekrar denenecek mesajların süresi dolana kadar beklediği kuyruk.
    public static string RetryQueueOf(string queue) => $"{queue}.retry";

    // İşlenemeyen mesajların elle incelenmek üzere bekletildiği kuyruk.
    public static string DeadLetterQueueOf(string queue) => $"{queue}.dead";

    // Her uygulama bağlanınca çalıştırır. Zaten varsa hiçbir şey değişmez.
    // Böylece hangi uygulama önce açılırsa açılsın, mesajın gideceği kuyruk hazırdır.
    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);

        await DeclareQueueAsync(channel, StockDecreaseQueue, [OrderCreatedKey], cancellationToken);
        await DeclareQueueAsync(channel, StockResultQueue, [StockDecreasedKey, StockRejectedKey], cancellationToken);
        await DeclareQueueAsync(channel, NotificationQueue, [OrderCompletedKey], cancellationToken);
    }

    private static async Task DeclareQueueAsync(
        IChannel channel, string queue, string[] routingKeys, CancellationToken cancellationToken)
    {
        await channel.QueueDeclareAsync(
            queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);

        // Bu kuyruğu kimse dinlemez. Mesajın süresi dolunca RabbitMQ onu ana kuyruğa geri gönderir.
        var returnToMainQueue = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = queue
        };
        await channel.QueueDeclareAsync(
            RetryQueueOf(queue), durable: true, exclusive: false, autoDelete: false, returnToMainQueue,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            DeadLetterQueueOf(queue), durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);

        foreach (var routingKey in routingKeys)
            await channel.QueueBindAsync(queue, Exchange, routingKey, cancellationToken: cancellationToken);
    }
}
