using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Waitlist;

public static class WaitlistEndpoints
{
    public static IEndpointRouteBuilder MapWaitlistEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/waitlist")
            .WithTags("Waitlist (patient)")
            .RequireAuthorization(p => p.RequireRole(Roles.Patient))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/", async (JoinWaitlist.Request request, ClaimsPrincipal user, JoinWaitlist.Handler handler, CancellationToken ct) =>
            {
                var entry = await handler.HandleAsync(user.GetUserId(), request, ct);
                return TypedResults.Created($"/api/v1/waitlist/{entry.Id}", entry);
            })
            .WithValidation<JoinWaitlist.Request>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("JoinWaitlist")
            .WithSummary("Join the waitlist for a doctor on a day")
            .WithDescription("When an appointment that day is cancelled, the longest-waiting patient is notified.");

        group.MapGet("/mine", (ClaimsPrincipal user, GetMyWaitlist.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetUserId(), ct))
            .Produces<IReadOnlyList<WaitlistEntryDto>>()
            .WithName("GetMyWaitlist")
            .WithSummary("My current waitlist entries");

        group.MapDelete("/{id:int}", async (int id, ClaimsPrincipal user, LeaveWaitlist.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(user.GetUserId(), id, ct);
                return TypedResults.NoContent();
            })
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("LeaveWaitlist")
            .WithSummary("Leave a waitlist");

        return app;
    }
}
