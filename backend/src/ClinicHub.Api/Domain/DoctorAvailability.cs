namespace ClinicHub.Api.Domain;

/// <summary>
/// A recurring weekly working window, e.g. "Mondays 09:00-13:00 in 30 minute slots".
/// Times are clinic-local wall-clock times.
/// </summary>
public class DoctorAvailability
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public int SlotMinutes { get; set; }

    public Doctor Doctor { get; set; } = null!;
}
