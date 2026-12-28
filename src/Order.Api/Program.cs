using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Endpoints;
using OrderApi.Messaging;
using OrderApi.Services;
using Serilog;
using Shared.Logging;
using Shared.Messaging;
using Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppLogging();
builder.Services.AddValidation();

builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("OrderDb")));
builder.Services.AddScoped<OrderRepository>();
builder.Services.AddScoped<OrderService>();

builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddSingleton(builder.Configuration.GetRequiredSection("Retry").Get<RetrySettings>()!);
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddHostedService<StockResultConsumer>();

var app = builder.Build();

// Tabloları açılışta oluşturur/günceller. Yerel kurulum için pratik; canlıda ayrı adım olmalı.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<OrderDbContext>().Database.MigrateAsync();
}

// Sıra önemli: önce correlation id, sonra istek logu, en içte hata yakalama.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapOrderEndpoints();

app.Run();
