using System.Text.Json;
using System.Text.Json.Serialization;
using ClinicHub.Api.Common;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.OpenApi;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Api.Features.Auth;
using ClinicHub.Api.Features.Dashboard;
using ClinicHub.Api.Features.Doctors;
using ClinicHub.Api.Features.Scheduling;
using ClinicHub.Api.Features.Specialties;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.AddClinicLogging();
builder.AddClinicTelemetry();
var services = builder.Services;
var configuration = builder.Configuration;

// ---- Infrastructure -------------------------------------------------------------------------
services.AddDbContext<ClinicHubDbContext>(options =>
    options.UseSqlServer(configuration.GetConnectionString("ClinicHub"), sql => sql.EnableRetryOnFailure(maxRetryCount: 3)));
services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();

services.AddSingleton(TimeProvider.System);
services.Configure<ClinicOptions>(configuration.GetSection(ClinicOptions.SectionName));
services.AddSingleton<IClinicClock, ClinicClock>();

services.AddValidatorsFromAssemblyContaining<Program>();
services.AddFeatureHandlers(typeof(Program).Assembly);
services.AddScoped<SlotAvailabilityService>();
services.AddScoped<DbSeeder>();

services.AddExceptionHandler<GlobalExceptionHandler>();
services.AddClinicProblemDetails();

services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});
services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter())); // keeps Swagger enum schemas as strings

// ---- Auth -----------------------------------------------------------------------------------
var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey) || jwt.SigningKey.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey must be configured (at least 32 characters). Use user-secrets or the Jwt__SigningKey environment variable.");
}

services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
services.AddSingleton<ITokenService, TokenService>();
services.AddSingleton<IPasswordService, PasswordService>();

services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = TokenService.CreateSigningKey(jwt.SigningKey),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = ClinicClaims.Role
        };
    });
services.AddAuthorization();

// ---- Web ------------------------------------------------------------------------------------
const string CorsPolicy = "Frontend";
services.AddCors(options => options.AddPolicy(CorsPolicy, policy =>
    policy.WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
        .AllowAnyHeader()
        .AllowAnyMethod()));

services.AddHealthChecks().AddDbContextCheck<ClinicHubDbContext>("database");
services.AddClinicApiVersioningAndSwagger();

var app = builder.Build();

app.UseCorrelationId();
app.UseClinicRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.DocumentTitle = "ClinicHub API");
}

app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync })
    .WithTags("Health");

app.MapVersionedApi()
    .MapAuthEndpoints()
    .MapSpecialtyEndpoints()
    .MapDoctorEndpoints()
    .MapScheduleEndpoints()
    .MapAppointmentEndpoints()
    .MapDashboardEndpoints();

await InitializeDatabaseAsync(app);

app.Run();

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
