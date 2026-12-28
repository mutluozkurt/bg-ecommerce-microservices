using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace Shared.Logging;

public static class LoggingExtensions
{
    // Dört uygulama da aynı log ayarını kullanır: konsol + Seq.
    // Log seviyeleri ve Seq adresi appsettings.json'dan gelir.
    public static void AddAppLogging(this IHostApplicationBuilder builder)
    {
        var seqUrl = builder.Configuration["Seq:Url"]
            ?? throw new InvalidOperationException("Seq:Url ayarı eksik.");

        builder.Services.AddSerilog(logger => logger
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Service", builder.Environment.ApplicationName)
            .WriteTo.Console()
            .WriteTo.Seq(seqUrl));
    }
}
