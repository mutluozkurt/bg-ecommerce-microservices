using Serilog;
using Shared.Logging;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppLogging();

var app = builder.Build();

app.UseSerilogRequestLogging();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));

app.Run();
