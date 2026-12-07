using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Specialties;

public static class SpecialtyEndpoints
{
    public static IEndpointRouteBuilder MapSpecialtyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/specialties").WithTags("Specialties");

        group.MapGet("/", (ListSpecialties.Handler handler, CancellationToken ct) => handler.HandleAsync(ct))
            .WithSummary("List specialties")
            .AllowAnonymous();

        var admin = group.MapGroup("/").RequireAuthorization(p => p.RequireRole(Roles.Admin));

        admin.MapPost("/", async (SpecialtyRequest request, CreateSpecialty.Handler handler, CancellationToken ct) =>
            {
                var created = await handler.HandleAsync(request, ct);
                return Results.Created($"/api/specialties/{created.Id}", created);
            })
            .WithValidation<SpecialtyRequest>()
            .Produces<SpecialtyDto>(StatusCodes.Status201Created)
            .WithSummary("Create a specialty (admin)");

        admin.MapPut("/{id:int}", (int id, SpecialtyRequest request, UpdateSpecialty.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, request, ct))
            .WithValidation<SpecialtyRequest>()
            .WithSummary("Update a specialty (admin)");

        admin.MapDelete("/{id:int}", async (int id, DeleteSpecialty.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(id, ct);
                return Results.NoContent();
            })
            .WithSummary("Delete a specialty without doctors (admin)");

        return app;
    }
}
