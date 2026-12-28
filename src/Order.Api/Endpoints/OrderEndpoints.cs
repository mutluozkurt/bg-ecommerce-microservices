using OrderApi.Services;
using Shared.Web;

namespace OrderApi.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/orders", async (
            CreateOrderRequest request, OrderService service, HttpContext context, CancellationToken cancellationToken) =>
        {
            var order = await service.CreateAsync(request, context.GetCorrelationId(), cancellationToken);

            // 202: sipariş alındı ama sonucu henüz belli değil.
            return Results.Accepted($"/orders/{order.Id}", OrderResponse.From(order));
        });

        app.MapGet("/orders/{id:guid}", async (
            Guid id, OrderService service, CancellationToken cancellationToken) =>
        {
            var order = await service.GetAsync(id, cancellationToken);
            return order is null ? Results.NotFound() : Results.Ok(OrderResponse.From(order));
        });
    }
}
