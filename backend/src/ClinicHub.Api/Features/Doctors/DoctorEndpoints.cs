using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Doctors;

public static class DoctorEndpoints
{
    public static IEndpointRouteBuilder MapDoctorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/doctors").WithTags("Doctors");

        group.MapGet("/", (int? specialtyId, bool? includeInactive, ListDoctors.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(specialtyId, includeInactive ?? false, ct))
            .Produces<IReadOnlyList<DoctorDto>>()
            .WithName("ListDoctors")
            .WithSummary("List doctors, optionally filtered by specialty")
            .AllowAnonymous();

        group.MapGet("/{id:int}", (int id, GetDoctor.Handler handler, CancellationToken ct) => handler.HandleAsync(id, ct))
            .Produces<DoctorDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetDoctor")
            .WithSummary("Get a doctor")
            .AllowAnonymous();

        group.MapGet("/{id:int}/slots", (int id, DateOnly date, GetAvailableSlots.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, date, ct))
            .Produces<GetAvailableSlots.Response>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("GetAvailableSlots")
            .WithSummary("Bookable slots for a doctor on a date")
            .WithDescription("`date` is a clinic-local calendar date (yyyy-MM-dd). Slots are clinic-local times without offset.")
            .RequireAuthorization();

        var admin = group.MapGroup("/")
            .RequireAuthorization(p => p.RequireRole(Roles.Admin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        admin.MapPost("/", async (CreateDoctor.Request request, CreateDoctor.Handler handler, CancellationToken ct) =>
            {
                var created = await handler.HandleAsync(request, ct);
                return TypedResults.Created($"/api/v1/doctors/{created.Id}", created);
            })
            .WithValidation<CreateDoctor.Request>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateDoctor")
            .WithSummary("Create a doctor account and profile (admin)");

        admin.MapPut("/{id:int}", (int id, UpdateDoctor.Request request, UpdateDoctor.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, request, ct))
            .WithValidation<UpdateDoctor.Request>()
            .Produces<DoctorDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .WithName("UpdateDoctor")
            .WithSummary("Update, activate or deactivate a doctor (admin)");

        return app;
    }
}
