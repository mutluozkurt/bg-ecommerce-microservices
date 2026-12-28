using NotificationApi.Services;

namespace NotificationApi.Endpoints;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/notifications", async (
            SendNotificationRequest request, NotificationService service, CancellationToken cancellationToken) =>
        {
            await service.SendAsync(request, cancellationToken);
            return Results.Ok();
        });
    }
}
