using System.Diagnostics;

namespace ClinicHub.Api.Common.Errors;

public static class ProblemDetailsSetup
{
    /// <summary>
    /// Every error response (exceptions, validation, 401/403/404 status codes, rate limiting) goes through
    /// <see cref="IProblemDetailsService"/>, so this is the single place that stamps them with
    /// <c>traceId</c> (W3C trace id, matches logs and traces) and the request path as <c>instance</c>.
    /// </summary>
    public static IServiceCollection AddClinicProblemDetails(this IServiceCollection services) =>
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var http = context.HttpContext;
            context.ProblemDetails.Instance ??= $"{http.Request.Method} {http.Request.Path}";
            context.ProblemDetails.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
        });
}
