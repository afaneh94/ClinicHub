using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Dashboard;

public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/dashboard")
            .WithTags("Dashboard (admin)")
            .RequireAuthorization(p => p.RequireRole(Roles.Admin))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/stats", (DateOnly? from, DateOnly? to, GetDashboardStats.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(from, to, ct))
            .Produces<GetDashboardStats.Response>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("GetDashboardStats")
            .WithSummary("Appointment statistics for a period")
            .WithDescription("Defaults to the 30 days ending one week from today. Served by Dapper in a single round trip.");

        return app;
    }
}
