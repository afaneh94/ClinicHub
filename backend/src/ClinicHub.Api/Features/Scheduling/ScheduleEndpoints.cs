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
        var group = app.MapGroup("/api/schedule")
            .WithTags("Schedule (doctor)")
            .RequireAuthorization(policy => policy.RequireRole(Roles.Doctor));

        group.MapGet("/availability", (ClaimsPrincipal user, GetMyAvailability.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), ct))
            .WithSummary("Get my weekly availability");

        group.MapPut("/availability", (SetMyAvailability.Request request, ClaimsPrincipal user, SetMyAvailability.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), request, ct))
            .WithValidation<SetMyAvailability.Request>()
            .WithSummary("Replace my weekly availability");

        group.MapGet("/time-off", (ClaimsPrincipal user, GetMyTimeOff.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), ct))
            .WithSummary("List my current and upcoming time off");

        group.MapPost("/time-off", async (AddTimeOff.Request request, ClaimsPrincipal user, AddTimeOff.Handler handler, CancellationToken ct) =>
            {
                var response = await handler.HandleAsync(user.GetDoctorId(), request, ct);
                return Results.Created($"/api/schedule/time-off/{response.TimeOff.Id}", response);
            })
            .WithValidation<AddTimeOff.Request>()
            .Produces<AddTimeOff.Response>(StatusCodes.Status201Created)
            .WithSummary("Block a date range");

        group.MapDelete("/time-off/{id:int}", async (int id, ClaimsPrincipal user, RemoveTimeOff.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(user.GetDoctorId(), id, ct);
                return Results.NoContent();
            })
            .WithSummary("Remove a time-off block");

        return app;
    }
}
