using ClinicHub.Api.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace ClinicHub.Api.Common.Health;

/// <summary>
/// Liveness and readiness are separate on purpose: an orchestrator restarts the container when
/// <c>/health/live</c> fails, but only stops routing traffic when <c>/health/ready</c> fails
/// (e.g. the database is briefly unreachable) - restarting would not fix a database outage.
/// </summary>
public static class HealthCheckSetup
{
    private const string ReadyTag = "ready";

    public static IServiceCollection AddClinicHealthChecks(this IServiceCollection services)
    {
        services.AddHealthChecks()
            .AddDbContextCheck<ClinicHubDbContext>("database", tags: [ReadyTag]);
        return services;
    }

    public static IEndpointRouteBuilder MapClinicHealthChecks(this IEndpointRouteBuilder app)
    {
        // Liveness: the process is up and serving requests; no dependencies are checked.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = HealthResponseWriter.WriteAsync
        }).WithTags("Health").DisableRateLimiting();

        // Readiness: dependencies needed to serve traffic (the database).
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadyTag),
            ResponseWriter = HealthResponseWriter.WriteAsync
        }).WithTags("Health").DisableRateLimiting();

        return app;
    }
}
