namespace ClinicHub.Api.Domain;

public class Doctor
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int SpecialtyId { get; set; }
    public string? Bio { get; set; }
    public bool IsActive { get; set; } = true;

    public User User { get; set; } = null!;
    public Specialty Specialty { get; set; } = null!;
    public ICollection<DoctorAvailability> Availability { get; set; } = new List<DoctorAvailability>();
    public ICollection<DoctorTimeOff> TimeOff { get; set; } = new List<DoctorTimeOff>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
