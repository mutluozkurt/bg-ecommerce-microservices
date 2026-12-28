using IntegrationWorker.Consumers;
using Shared.Logging;
using Shared.Messaging;

var builder = Host.CreateApplicationBuilder(args);

builder.AddAppLogging();

AddServiceClient(StockDecreaseConsumer.HttpClientName);
AddServiceClient(NotificationConsumer.HttpClientName);

builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddSingleton(builder.Configuration.GetRequiredSection("Retry").Get<RetrySettings>()!);
builder.Services.AddHostedService<StockDecreaseConsumer>();
builder.Services.AddHostedService<NotificationConsumer>();

var host = builder.Build();

host.Run();

// HTTP isteği geçici hatada (5xx, 408, 429, bağlantı hatası, zaman aşımı) kısa süre sonra tekrarlanır.
// Toplam en fazla: 3 teslim x 2 istek = 6 HTTP isteği.
void AddServiceClient(string name) =>
    builder.Services
        .AddHttpClient(name, client => client.BaseAddress = new Uri(builder.Configuration[$"Services:{name}"]!))
        .AddStandardResilienceHandler(options =>
            options.Retry.MaxRetryAttempts = builder.Configuration.GetValue<int>("HttpRetryCount"));
