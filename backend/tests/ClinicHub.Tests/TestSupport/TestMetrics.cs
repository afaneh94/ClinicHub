using System.Diagnostics.Metrics;
using ClinicHub.Api.Common.Observability;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicHub.Tests.TestSupport;

public static class TestMetrics
{
    private static readonly IMeterFactory MeterFactory =
        new ServiceCollection().AddMetrics().BuildServiceProvider().GetRequiredService<IMeterFactory>();

    public static ClinicMetrics Create() => new(MeterFactory);
}
