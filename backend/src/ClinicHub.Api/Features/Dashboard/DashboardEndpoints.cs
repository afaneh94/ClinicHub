using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Dashboard;

public static class DashboardEndpoints
{
    public static IEndpointRouteBuilder MapDashboardEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/dashboard")
            .WithTags("Dashboard (admin)")
            .RequireAuthorization(p => p.RequireRole(Roles.Admin));

        group.MapGet("/stats", (DateOnly? from, DateOnly? to, GetDashboardStats.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(from, to, ct))
            .WithSummary("Appointment statistics for a period (defaults to the 30 days ending one week from today)");

        return app;
    }
}
