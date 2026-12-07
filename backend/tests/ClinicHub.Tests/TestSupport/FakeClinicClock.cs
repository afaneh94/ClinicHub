using ClinicHub.Api.Common.Time;

namespace ClinicHub.Tests.TestSupport;

public sealed class FakeClinicClock(DateTime now) : IClinicClock
{
    public DateTime Now { get; set; } = now;
    public DateTime UtcNow => DateTime.SpecifyKind(Now, DateTimeKind.Utc); // clinic zone treated as UTC in tests
}
