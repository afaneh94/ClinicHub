namespace ClinicHub.Api.Features.Doctors;

public sealed record DoctorDto(
    int Id,
    int UserId,
    string FullName,
    string Email,
    int SpecialtyId,
    string SpecialtyName,
    string? Bio,
    bool IsActive);
