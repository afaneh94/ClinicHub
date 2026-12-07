using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Health;
using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Notifications;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.OpenApi;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Common.Security;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Api.Features.Audit;
using ClinicHub.Api.Features.Auth;
using ClinicHub.Api.Features.Dashboard;
using ClinicHub.Api.Features.Doctors;
using ClinicHub.Api.Features.Notifications;
using ClinicHub.Api.Features.Reminders;
using ClinicHub.Api.Features.Scheduling;
using ClinicHub.Api.Features.Specialties;
using ClinicHub.Api.Features.Waitlist;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
builder.AddClinicLogging();
builder.AddClinicTelemetry();

var services = builder.Services;
var configuration = builder.Configuration;

// ---- Infrastructure -------------------------------------------------------------------------
services.AddDbContext<ClinicHubDbContext>(options =>
    options.UseSqlServer(configuration.GetConnectionString("ClinicHub"), sql => sql.EnableRetryOnFailure(maxRetryCount: 3)));
services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();

services.AddSingleton(TimeProvider.System);
services.AddClinicOptions();
services.AddSingleton<IClinicClock, ClinicClock>();

services.AddValidatorsFromAssemblyContaining<Program>();
services.AddFeatureHandlers(typeof(Program).Assembly);
services.AddScoped<SlotAvailabilityService>();
services.AddScoped<SlotBooking>();
services.AddScoped<WaitlistPromotion>();
services.AddScoped<DbSeeder>();
services.AddScoped<SessionIssuer>();
services.AddScoped<IAuditTrail, AuditTrail>();
services.AddHttpContextAccessor();
services.AddClinicOutbox(configuration, typeof(Program).Assembly);
services.AddScoped<INotificationSender, SimulatedNotificationSender>();
services.AddAppointmentReminders(configuration);

services.AddExceptionHandler<GlobalExceptionHandler>();
services.AddClinicProblemDetails();

services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});
services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())); // keeps Swagger enum schemas as strings

// ---- Security -------------------------------------------------------------------------------
services.AddClinicAuth(builder.Environment);
services.AddClinicRateLimiting();
services.AddClinicForwardedHeaders(configuration);

const string CorsPolicy = "Frontend";
services.AddCors(options => options.AddPolicy(CorsPolicy, policy =>
    policy.WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)));

// ---- Web ------------------------------------------------------------------------------------
services.AddClinicHealthChecks();
services.AddClinicApiVersioningAndSwagger();

var app = builder.Build();

app.UseClinicForwardedHeaders(configuration);
app.UseCorrelationId();
app.UseClinicRequestLogging();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "ClinicHub API");
}
else
{
    app.UseHsts();
}

app.UseCors(CorsPolicy);
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapClinicHealthChecks();

app.MapVersionedApi()
    .MapAuthEndpoints()
    .MapSpecialtyEndpoints()
    .MapDoctorEndpoints()
    .MapScheduleEndpoints()
    .MapAppointmentEndpoints()
    .MapDashboardEndpoints()
    .MapAuditEndpoints()
    .MapNotificationEndpoints()
    .MapWaitlistEndpoints();

await InitializeDatabaseAsync(app);

await app.RunAsync();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    var config = app.Configuration;
    await using var scope = app.Services.CreateAsyncScope();

    if (config.GetValue<bool>("Database:MigrateOnStartup"))
    {
        await scope.ServiceProvider.GetRequiredService<ClinicHubDbContext>().Database.MigrateAsync();
    }

    if (config.GetValue<bool>("Database:SeedDemoData"))
    {
        await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
    }
}

// Exposed for WebApplicationFactory-based tests.
public partial class Program;
