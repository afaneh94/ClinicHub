using Microsoft.AspNetCore.HttpOverrides;

namespace ClinicHub.Api.Common.Security;

public static class ForwardedHeadersSetup
{
    private const string KnownNetworksKey = "ForwardedHeaders:KnownNetworks";

    /// <summary>
    /// Honour X-Forwarded-For/Proto only from explicitly trusted proxy networks (e.g. the Docker network
    /// in front of the API). Without this, every client behind nginx would share one rate-limit bucket;
    /// trusting any proxy would let clients spoof their IP. Disabled when no networks are configured.
    /// </summary>
    public static IServiceCollection AddClinicForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var networks = configuration.GetSection(KnownNetworksKey).Get<string[]>() ?? [];
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var network in networks)
            {
                options.KnownNetworks.Add(IPNetwork.Parse(network));
            }
        });
        return services;
    }

    public static IApplicationBuilder UseClinicForwardedHeaders(this IApplicationBuilder app, IConfiguration configuration) =>
        configuration.GetSection(KnownNetworksKey).Get<string[]>() is { Length: > 0 }
            ? app.UseForwardedHeaders()
            : app;
}
