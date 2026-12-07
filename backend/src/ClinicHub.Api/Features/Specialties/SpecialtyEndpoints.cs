using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Specialties;

public static class SpecialtyEndpoints
{
    public static IEndpointRouteBuilder MapSpecialtyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/specialties").WithTags("Specialties");

        group.MapGet("/", (ListSpecialties.Handler handler, CancellationToken ct) => handler.HandleAsync(ct))
            .Produces<IReadOnlyList<SpecialtyDto>>()
            .WithName("ListSpecialties")
            .WithSummary("List specialties with their number of active doctors")
            .AllowAnonymous();

        var admin = group.MapGroup("/")
            .RequireAuthorization(p => p.RequireRole(Roles.Admin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        admin.MapPost("/", async (SpecialtyRequest request, CreateSpecialty.Handler handler, CancellationToken ct) =>
            {
                var created = await handler.HandleAsync(request, ct);
                return TypedResults.Created($"/api/v1/specialties/{created.Id}", created);
            })
            .WithValidation<SpecialtyRequest>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateSpecialty")
            .WithSummary("Create a specialty (admin)");

        admin.MapPut("/{id:int}", (int id, SpecialtyRequest request, UpdateSpecialty.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, request, ct))
            .WithValidation<SpecialtyRequest>()
            .Produces<SpecialtyDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("UpdateSpecialty")
            .WithSummary("Update a specialty (admin)");

        admin.MapDelete("/{id:int}", async (int id, DeleteSpecialty.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(id, ct);
                return TypedResults.NoContent();
            })
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("DeleteSpecialty")
            .WithSummary("Delete a specialty that has no doctors (admin)");

        return app;
    }
}
