using System.Security.Claims;
using ClinicHub.Api.Common.Auth;

namespace ClinicHub.Api.Features.Notifications;

public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/notifications")
            .WithTags("Notifications")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/", (ClaimsPrincipal user, GetMyNotifications.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetUserId(), ct))
            .Produces<GetMyNotifications.Response>()
            .WithName("GetMyNotifications")
            .WithSummary("My latest in-app notifications and unread count");

        group.MapPost("/{id:long}/read", async (long id, ClaimsPrincipal user, MarkNotificationsRead.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(user.GetUserId(), id, ct);
                return TypedResults.NoContent();
            })
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("MarkNotificationRead")
            .WithSummary("Mark one notification as read");

        group.MapPost("/read-all", async (ClaimsPrincipal user, MarkNotificationsRead.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(user.GetUserId(), null, ct);
                return TypedResults.NoContent();
            })
            .WithName("MarkAllNotificationsRead")
            .WithSummary("Mark all my notifications as read");

        return app;
    }
}
