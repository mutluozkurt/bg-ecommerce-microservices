using Microsoft.EntityFrameworkCore;
using NotificationApi.Data;
using NotificationApi.Endpoints;
using NotificationApi.Senders;
using NotificationApi.Services;
using Serilog;
using Shared.Logging;
using Shared.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppLogging();
builder.Services.AddValidation();

builder.Services.AddDbContext<NotificationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("NotificationDb")));
builder.Services.AddScoped<NotificationRepository>();
builder.Services.AddScoped<NotificationService>();

// NotificationService ikisini birden liste olarak alır.
builder.Services.AddScoped<INotificationSender, EmailSender>();
builder.Services.AddScoped<INotificationSender, SmsSender>();

var app = builder.Build();

// Tabloları açılışta oluşturur/günceller. Yerel kurulum için pratik; canlıda ayrı adım olmalı.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
}

// Sıra önemli: önce correlation id, sonra istek logu, en içte hata yakalama.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapNotificationEndpoints();

app.Run();
