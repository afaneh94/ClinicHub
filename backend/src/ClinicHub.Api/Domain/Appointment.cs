namespace ClinicHub.Api.Domain;

/// <summary>
/// A booked visit. <see cref="StartTime"/> and <see cref="EndTime"/> are clinic-local
/// wall-clock times (DateTimeKind.Unspecified); see README "Date and time handling".
/// </summary>
public class Appointment
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public int PatientId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Scheduled;
    public string? Reason { get; set; }
    public string? VisitNotes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>Set when this appointment replaced another one through a reschedule.</summary>
    public int? RescheduledFromAppointmentId { get; set; }

    public Doctor Doctor { get; set; } = null!;
    public User Patient { get; set; } = null!;
}
