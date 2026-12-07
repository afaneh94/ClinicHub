namespace ClinicHub.Api.Domain;

/// <summary>A blocked date range (inclusive) during which the doctor takes no bookings.</summary>
public class DoctorTimeOff
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? Reason { get; set; }

    public Doctor Doctor { get; set; } = null!;

    public bool Covers(DateOnly date) => date >= StartDate && date <= EndDate;
}
