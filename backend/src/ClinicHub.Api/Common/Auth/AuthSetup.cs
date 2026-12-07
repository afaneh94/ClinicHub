using ClinicHub.Api.Common.Time;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ClinicHub.Api.Common.Auth;

public static class AuthSetup
{
    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddClinicAuth(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(o => environment.IsDevelopment() || !o.SigningKey.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase),
                "Jwt:SigningKey still contains the development placeholder; supply a real key via Jwt__SigningKey.")
            .ValidateOnStart();

        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<IPasswordService, PasswordService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured from validated options (not read eagerly from IConfiguration) so tests and
        // environments can override them, and a missing key fails fast at startup.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, TimeProvider>((options, jwtOptions, timeProvider) =>
            {
                var jwt = jwtOptions.Value;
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
                    // Lifetime is checked against the injected TimeProvider - the same clock that issued
                    // the token - so a fake clock in tests or a skewed host cannot disagree with itself.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = timeProvider.GetUtcNow().UtcDateTime;
                        return (notBefore is null || notBefore.Value <= now + ClockSkew)
                               && (expires is null || expires.Value > now - ClockSkew);
                    },
                    NameClaimType = "name",
                    RoleClaimType = ClinicClaims.Role
                };
            });

        services.AddAuthorization();
        return services;
    }

    public static IServiceCollection AddClinicOptions(this IServiceCollection services)
    {
        services.AddOptions<ClinicOptions>()
            .BindConfiguration(ClinicOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZoneId, out _),
                "Clinic:TimeZoneId is not a known time zone id.")
            .ValidateOnStart();
        return services;
    }
}
