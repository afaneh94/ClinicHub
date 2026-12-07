using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace ClinicHub.Api.Common.Observability;

public static class TelemetrySetup
{
    /// <summary>
    /// OpenTelemetry traces and metrics for ASP.NET Core, HttpClient, SqlClient and the ClinicHub meter.
    /// Exporting is opt-in: the OTLP exporter is only added when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set
    /// (environment variable or configuration), so local runs and tests have no collector dependency.
    /// </summary>
    public static WebApplicationBuilder AddClinicTelemetry(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ClinicMetrics>();

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(
                serviceName: builder.Configuration["OTEL_SERVICE_NAME"] ?? "clinichub-api",
                serviceVersion: typeof(TelemetrySetup).Assembly.GetName().Version?.ToString()))
            .WithTracing(tracing => tracing
                .AddSource(ClinicDiagnostics.ActivitySourceName)
                .AddAspNetCoreInstrumentation(options =>
                    options.Filter = context => !context.Request.Path.StartsWithSegments("/health"))
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(ClinicMetrics.MeterName)
                .AddMeter("System.Runtime")
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            telemetry.UseOtlpExporter();
        }

        return builder;
    }
}
