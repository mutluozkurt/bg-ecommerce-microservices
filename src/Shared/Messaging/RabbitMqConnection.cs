using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace Shared.Messaging;

// Uygulama boyunca tek bağlantı kullanılır.
// Bağlantı ilk ihtiyaç anında kurulur; bu sayede uygulama RabbitMQ kapalıyken de açılır.
public class RabbitMqConnection(IConfiguration configuration) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        // Aynı anda iki yerden çağrılırsa iki bağlantı açılmasın.
        await _lock.WaitAsync(cancellationToken);
        try
        {
            // Sonradan kopan bağlantıyı RabbitMQ.Client kendisi yeniler.
            _connection ??= await ConnectAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IConnection> ConnectAsync(CancellationToken cancellationToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMq:HostName"]!,
            UserName = configuration["RabbitMq:UserName"]!,
            Password = configuration["RabbitMq:Password"]!
        };

        var connection = await factory.CreateConnectionAsync(cancellationToken);
        try
        {
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            await RabbitMqTopology.DeclareAsync(channel, cancellationToken);
            return connection;
        }
        catch
        {
            // Kuyruklar tanımlanamadıysa yarım bağlantıyı açık bırakma.
            await connection.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();
    }
}
