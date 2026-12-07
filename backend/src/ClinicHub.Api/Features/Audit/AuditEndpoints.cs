using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Audit;

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/audit")
            .WithTags("Audit (admin)")
            .RequireAuthorization(p => p.RequireRole(Roles.Admin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/", ([AsParameters] ListAuditLog.Query query, ListAuditLog.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(query, ct))
            .Produces<PagedResult<AuditLogEntryDto>>()
            .WithName("ListAuditLog")
            .WithSummary("Audit trail of sensitive actions, newest first (admin)")
            .WithDescription("Filter by action (e.g. Appointment.Cancelled), user id and UTC date range.");

        return app;
    }
}
