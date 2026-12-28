using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace Shared.Web;

// İstekte X-Correlation-Id varsa onu kullanır, yoksa yeni üretir.
// Id, bu istek sırasında yazılan bütün loglara eklenir.
public class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext context)
    {
        if (!Guid.TryParse(context.Request.Headers[HeaderName], out var correlationId))
            correlationId = Guid.NewGuid();

        context.Items[HeaderName] = correlationId;
        context.Response.Headers[HeaderName] = correlationId.ToString();

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}

public static class CorrelationIdExtensions
{
    public static Guid GetCorrelationId(this HttpContext context) =>
        (Guid)context.Items[CorrelationIdMiddleware.HeaderName]!;
}
