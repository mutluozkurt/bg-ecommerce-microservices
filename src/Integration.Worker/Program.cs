using IntegrationWorker.Consumers;
using Shared.Logging;
using Shared.Messaging;

var builder = Host.CreateApplicationBuilder(args);

builder.AddAppLogging();

builder.Services.AddHttpClient(StockDecreaseConsumer.HttpClientName, client =>
    client.BaseAddress = new Uri(builder.Configuration["Services:StockApi"]!));

builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddHostedService<StockDecreaseConsumer>();

var host = builder.Build();

host.Run();
