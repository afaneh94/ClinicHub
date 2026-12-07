using System.Reflection;

namespace ClinicHub.Api.Common.Messaging;

public static class MessagingSetup
{
    public static IServiceCollection AddClinicOutbox(this IServiceCollection services, IConfiguration configuration, Assembly handlersAssembly)
    {
        services.AddOptions<OutboxOptions>()
            .BindConfiguration(OutboxOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IOutbox, Outbox>();
        services.AddSingleton<OutboxDispatcher>();

        var handlerTypes = handlersAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IOutboxMessageHandler).IsAssignableFrom(t));
        foreach (var type in handlerTypes)
        {
            services.AddScoped(typeof(IOutboxMessageHandler), type);
        }

        if (configuration.GetValue($"{OutboxOptions.SectionName}:Enabled", defaultValue: true))
        {
            services.AddHostedService<OutboxProcessor>();
        }

        return services;
    }
}
