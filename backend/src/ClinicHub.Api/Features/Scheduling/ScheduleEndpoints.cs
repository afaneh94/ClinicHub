using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Scheduling;

/// <summary>Endpoints for a signed-in doctor to manage their own weekly schedule and time off.</summary>
public static class ScheduleEndpoints
{
    public static IEndpointRouteBuilder MapScheduleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/schedule")
            .WithTags("Schedule (doctor)")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Doctor))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/availability", (ClaimsPrincipal user, GetMyAvailability.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), ct))
            .Produces<IReadOnlyList<AvailabilityWindowDto>>()
            .WithName("GetMyAvailability")
            .WithSummary("Get my weekly availability");

        group.MapPut("/availability", (SetMyAvailability.Request request, ClaimsPrincipal user, SetMyAvailability.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), request, ct))
            .WithValidation<SetMyAvailability.Request>()
            .Produces<IReadOnlyList<AvailabilityWindowDto>>()
            .WithName("SetMyAvailability")
            .WithSummary("Replace my weekly availability");

        group.MapGet("/time-off", (ClaimsPrincipal user, GetMyTimeOff.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), ct))
            .Produces<IReadOnlyList<TimeOffDto>>()
            .WithName("GetMyTimeOff")
            .WithSummary("List my current and upcoming time off");

        group.MapPost("/time-off", async (AddTimeOff.Request request, ClaimsPrincipal user, AddTimeOff.Handler handler, CancellationToken ct) =>
            {
                var response = await handler.HandleAsync(user.GetDoctorId(), request, ct);
                return TypedResults.Created($"/api/v1/schedule/time-off/{response.TimeOff.Id}", response);
            })
            .WithValidation<AddTimeOff.Request>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("AddTimeOff")
            .WithSummary("Block a date range")
            .WithDescription("The response reports how many scheduled appointments fall inside the new block.");

        group.MapDelete("/time-off/{id:int}", async (int id, ClaimsPrincipal user, RemoveTimeOff.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(user.GetDoctorId(), id, ct);
                return TypedResults.NoContent();
            })
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("RemoveTimeOff")
            .WithSummary("Remove a time-off block");

        return app;
    }
}
