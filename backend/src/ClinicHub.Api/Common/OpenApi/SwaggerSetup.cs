using Asp.Versioning;
using ClinicHub.Api.Common.Http;
using Microsoft.OpenApi.Models;

namespace ClinicHub.Api.Common.OpenApi;

public static class SwaggerSetup
{
    public static IServiceCollection AddClinicApiVersioningAndSwagger(this IServiceCollection services)
    {
        services.AddApiVersioning(options =>
            {
                options.DefaultApiVersion = ApiRoutes.V1;
                options.ReportApiVersions = true; // api-supported-versions response header
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddApiExplorer(options =>
            {
                options.GroupNameFormat = "'v'V";          // swagger document "v1"
                options.SubstituteApiVersionInUrl = true; // show /api/v1/... instead of /api/v{version}/...
            });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "ClinicHub API",
                Version = "v1",
                Description = "Clinic appointment booking API (vertical slices, Minimal APIs, EF Core + Dapper). " +
                              "Errors are RFC 7807 problem details carrying a traceId."
            });

            // Slices use nested types such as BookAppointment.Request; make schema ids unique and readable.
            options.CustomSchemaIds(SchemaId);

            var scheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Description = "Paste the accessToken returned by /api/v1/auth/login.",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            };
            options.AddSecurityDefinition("Bearer", scheme);
            options.AddSecurityRequirement(new OpenApiSecurityRequirement { [scheme] = [] });
        });

        return services;
    }

    private static string SchemaId(Type type)
    {
        var name = type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]}Of{string.Join("And", type.GetGenericArguments().Select(SchemaId))}"
            : type.Name;

        return type.DeclaringType is { } parent ? $"{SchemaId(parent)}{name}" : name;
    }
}
