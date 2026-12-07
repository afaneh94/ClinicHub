namespace ClinicHub.Api.Domain;

/// <summary>
/// A patient waiting for any slot with a doctor on a given day. When an appointment on that day is
/// released, the longest-waiting patient is notified (first come, first notified - not a reservation).
/// </summary>
public class WaitlistEntry
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public int PatientId { get; set; }
    public DateOnly Date { get; set; }
    public WaitlistStatus Status { get; set; } = WaitlistStatus.Waiting;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? NotifiedAtUtc { get; set; }

    public Doctor Doctor { get; set; } = null!;
    public User Patient { get; set; } = null!;
}

public enum WaitlistStatus
{
    Waiting,
    Notified,
    Removed
}
