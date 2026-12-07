namespace ClinicHub.IntegrationTests.Infrastructure;

/// <summary>
/// Settable clock injected as the application's <see cref="TimeProvider"/>, so every time-based rule
/// (past slots, cancellation cut-off, token expiry, outbox backoff, reminders) is deterministic.
/// Unlike FakeTimeProvider it can be moved backwards, which lets each test start from the same instant.
/// </summary>
public sealed class TestTimeProvider : TimeProvider
{
    /// <summary>Monday 7 January 2030, 08:00 UTC (the clinic runs on UTC in tests).</summary>
    public static readonly DateTimeOffset Start = new(2030, 1, 7, 8, 0, 0, TimeSpan.Zero);

    private DateTimeOffset _now = Start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Set(DateTimeOffset now) => _now = now;

    public void Advance(TimeSpan by) => _now += by;

    public void Reset() => _now = Start;
}
