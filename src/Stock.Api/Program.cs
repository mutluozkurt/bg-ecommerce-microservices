using Microsoft.EntityFrameworkCore;
using Serilog;
using Shared.Logging;
using Shared.Messaging;
using Shared.Web;
using StockApi.Data;
using StockApi.Endpoints;
using StockApi.Messaging;
using StockApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppLogging();
builder.Services.AddValidation();

builder.Services.AddDbContext<StockDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("StockDb")));
builder.Services.AddScoped<StockRepository>();
builder.Services.AddScoped<StockService>();

builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddHostedService<OutboxPublisher>();

var app = builder.Build();

// Tabloları açılışta oluşturur/günceller. Yerel kurulum için pratik; canlıda ayrı adım olmalı.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<StockDbContext>().Database.MigrateAsync();
}

// Sıra önemli: önce correlation id, sonra istek logu, en içte hata yakalama.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapStockEndpoints();

app.Run();
