using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace ClinicHub.Api.Common.Time;

public sealed class ClinicOptions
{
    public const string SectionName = "Clinic";

    /// <summary>IANA or Windows time zone id of the clinic. All appointment times are wall-clock times in this zone.</summary>
    [Required]
    public string TimeZoneId { get; set; } = "UTC";

    /// <summary>Patients may cancel only if the appointment starts more than this many hours from now.</summary>
    [Range(0, 72)]
    public int CancellationCutoffHours { get; set; } = 2;
}

/// <summary>
/// Single source of "now" for business rules, expressed in clinic-local time.
/// Abstracted so rules can be unit tested deterministically.
/// </summary>
public interface IClinicClock
{
    /// <summary>Current clinic-local wall-clock time (DateTimeKind.Unspecified).</summary>
    DateTime Now { get; }

    DateOnly Today => DateOnly.FromDateTime(Now);

    DateTime UtcNow { get; }
}

public sealed class ClinicClock(TimeProvider timeProvider, IOptions<ClinicOptions> options) : IClinicClock
{
    private readonly TimeZoneInfo _timeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public DateTime Now =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), _timeZone).DateTime, DateTimeKind.Unspecified);

    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;
}
