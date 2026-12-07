using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Doctors;

public static class DoctorEndpoints
{
    public static IEndpointRouteBuilder MapDoctorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/doctors").WithTags("Doctors");

        group.MapGet("/", (int? specialtyId, bool? includeInactive, ListDoctors.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(specialtyId, includeInactive ?? false, ct))
            .WithSummary("List doctors, optionally filtered by specialty")
            .AllowAnonymous();

        group.MapGet("/{id:int}", (int id, GetDoctor.Handler handler, CancellationToken ct) => handler.HandleAsync(id, ct))
            .WithSummary("Get a doctor")
            .AllowAnonymous();

        group.MapGet("/{id:int}/slots", (int id, DateOnly date, GetAvailableSlots.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, date, ct))
            .WithSummary("Get bookable slots for a doctor on a date (yyyy-MM-dd, clinic-local)")
            .RequireAuthorization();

        var admin = group.MapGroup("/").RequireAuthorization(p => p.RequireRole(Roles.Admin));

        admin.MapPost("/", async (CreateDoctor.Request request, CreateDoctor.Handler handler, CancellationToken ct) =>
            {
                var created = await handler.HandleAsync(request, ct);
                return Results.Created($"/api/doctors/{created.Id}", created);
            })
            .WithValidation<CreateDoctor.Request>()
            .Produces<DoctorDto>(StatusCodes.Status201Created)
            .WithSummary("Create a doctor account (admin)");

        admin.MapPut("/{id:int}", (int id, UpdateDoctor.Request request, UpdateDoctor.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, request, ct))
            .WithValidation<UpdateDoctor.Request>()
            .WithSummary("Update a doctor (admin)");

        return app;
    }
}
