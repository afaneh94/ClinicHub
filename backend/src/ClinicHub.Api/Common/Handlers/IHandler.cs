using System.Reflection;

namespace ClinicHub.Api.Common.Handlers;

/// <summary>
/// Marker for feature handlers. Each vertical slice exposes a plain handler class; they are
/// discovered by reflection and registered as scoped services (no mediator needed).
/// </summary>
public interface IHandler;

public static class HandlerRegistration
{
    public static IServiceCollection AddFeatureHandlers(this IServiceCollection services, Assembly assembly)
    {
        var handlerTypes = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IHandler).IsAssignableFrom(t));

        foreach (var type in handlerTypes)
        {
            services.AddScoped(type);
        }

        return services;
    }
}
