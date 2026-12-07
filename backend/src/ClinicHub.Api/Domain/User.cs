namespace ClinicHub.Api.Domain;

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public required string FullName { get; set; }
    public string? PhoneNumber { get; set; }
    public UserRole Role { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Doctor? DoctorProfile { get; set; }
}
