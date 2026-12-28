using Shared.Web;
using StockApi.Services;

namespace StockApi.Endpoints;

public static class StockEndpoints
{
    public static void MapStockEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/stock/decrease", async (
            DecreaseStockRequest request, StockService service, HttpContext context, CancellationToken cancellationToken) =>
        {
            var operation = await service.DecreaseAsync(request, context.GetCorrelationId(), cancellationToken);

            // Yetersiz stok da 200 döner: istek başarıyla işlendi, sonucu Rejected.
            return Results.Ok(DecreaseStockResponse.From(operation));
        });

        app.MapGet("/products/{id:int}", async (
            int id, StockService service, CancellationToken cancellationToken) =>
        {
            var product = await service.GetProductAsync(id, cancellationToken);
            return product is null ? Results.NotFound() : Results.Ok(ProductResponse.From(product));
        });
    }
}
