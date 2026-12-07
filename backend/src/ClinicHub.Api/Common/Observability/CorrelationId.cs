using System.Diagnostics;

namespace ClinicHub.Api.Common.Observability;

/// <summary>
/// Gives every request a correlation id: taken from the caller's <c>X-Correlation-ID</c> header when it is
/// well-formed, otherwise the W3C trace id of the current request. The id is echoed in the response header,
/// pushed into the logging scope (so every log line of the request carries it) and tagged on the trace.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-ID";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = Resolve(context);
        context.Items[CorrelationIdExtensions.ItemKey] = correlationId;
        Activity.Current?.SetTag("correlation.id", correlationId);

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }

    private static string Resolve(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        if (IsValid(incoming))
        {
            return incoming;
        }

        return Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
    }

    // Untrusted input ends up in logs and response headers: accept only short, plain tokens.
    private static bool IsValid(string value) =>
        value.Length is > 0 and <= MaxLength &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');
}

public static class CorrelationIdExtensions
{
    internal const string ItemKey = "ClinicHub.CorrelationId";

    public static string? GetCorrelationId(this HttpContext context) =>
        context.Items.TryGetValue(ItemKey, out var value) ? value as string : null;

    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
