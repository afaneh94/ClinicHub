using System.Globalization;
using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace ClinicHub.Api.Common.Observability;

public static class LoggingSetup
{
    /// <summary>
    /// Serilog: human-readable console output in Development, one compact JSON object per line elsewhere
    /// (what log shippers such as Fluent Bit, Loki or CloudWatch expect). Levels come from the
    /// "Serilog" configuration section; trace/span ids are attached automatically from <c>Activity.Current</c>.
    /// </summary>
    public static WebApplicationBuilder AddClinicLogging(this WebApplicationBuilder builder)
    {
        builder.Services.AddSerilog((services, logger) =>
        {
            logger.ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", builder.Environment.ApplicationName)
                .Enrich.WithProperty("Environment", builder.Environment.EnvironmentName)
                // GlobalExceptionHandler logs real failures (5xx) with context; the framework middleware would
                // additionally log every expected 404/409/422 exception as an "unhandled" error.
                .MinimumLevel.Override("Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware", LogEventLevel.Fatal);

            var useJson = builder.Configuration.GetValue("Logging:Json", !builder.Environment.IsDevelopment());
            if (useJson)
            {
                logger.WriteTo.Console(new RenderedCompactJsonFormatter());
            }
            else
            {
                logger.WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj} {Properties:j}{NewLine}{Exception}",
                    formatProvider: CultureInfo.InvariantCulture);
            }
        });

        return builder;
    }

    /// <summary>One structured log event per request (method, path, status, elapsed, user, correlation id).</summary>
    public static IApplicationBuilder UseClinicRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (context, _, exception) =>
                exception is not null || context.Response.StatusCode >= 500 ? LogEventLevel.Error
                : context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
                : LogEventLevel.Information;

            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                if (context.GetCorrelationId() is { } correlationId)
                {
                    diagnostics.Set("CorrelationId", correlationId);
                }

                if (context.User.FindFirstValue(JwtRegisteredClaimNames.Sub) is { } userId)
                {
                    diagnostics.Set("UserId", userId);
                }
            };
        });
}
