using System.ComponentModel.DataAnnotations;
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

        // Üst sınırlar: tek istekte bütün tablo çekilemesin, Skip hesabı int sınırını aşmasın.
        app.MapGet("/orders", async (
            OrderService service,
            CancellationToken cancellationToken,
            [Range(1, 1_000_000)] int page = 1,
            [Range(1, 50)] int pageSize = 10) =>
        {
            var (orders, counts) = await service.GetPageAsync(page, pageSize, cancellationToken);
            return Results.Ok(OrderListResponse.From(orders, counts));
        });

        app.MapGet("/orders/{id:guid}", async (
            Guid id, OrderService service, CancellationToken cancellationToken) =>
        {
            var order = await service.GetAsync(id, cancellationToken);
            return order is null ? Results.NotFound() : Results.Ok(OrderResponse.From(order));
        });
    }
}
