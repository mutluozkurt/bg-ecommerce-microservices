using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Shared.Web;

// Yakalanmamış hataları tek yerde loglar ve standart bir cevaba çevirir.
// Hata ayrıntısı istemciye gönderilmez, yalnızca loga yazılır.
public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (BadHttpRequestException exception)
        {
            // Bozuk JSON gibi istemci hataları.
            logger.LogWarning("Geçersiz istek: {Reason}", exception.Message);
            await Results.Problem("The request is not valid.", statusCode: exception.StatusCode).ExecuteAsync(context);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Beklenmeyen hata");
            await Results.Problem("An unexpected error occurred.", statusCode: 500).ExecuteAsync(context);
        }
    }
}
