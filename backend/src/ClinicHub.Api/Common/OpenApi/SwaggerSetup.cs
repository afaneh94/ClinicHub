using Microsoft.OpenApi.Models;

namespace ClinicHub.Api.Common.OpenApi;

public static class SwaggerSetup
{
    public static IServiceCollection AddClinicSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "ClinicHub API",
                Version = "v1",
                Description = "Clinic appointment booking API (vertical slices, Minimal APIs, EF Core + Dapper)."
            });

            // Slices use nested types such as BookAppointment.Request; make schema ids unique and readable.
            options.CustomSchemaIds(SchemaId);

            var scheme = new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Description = "Paste the access token returned by /api/auth/login.",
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
            ? $"{type.Name[..type.Name.IndexOf('`')]}Of{string.Join("And", type.GetGenericArguments().Select(SchemaId))}"
            : type.Name;

        return type.DeclaringType is { } parent ? $"{SchemaId(parent)}{name}" : name;
    }
}
