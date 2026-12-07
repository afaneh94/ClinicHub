namespace ClinicHub.Api.Domain;

public enum UserRole
{
    Admin,
    Doctor,
    Patient
}

/// <summary>Role names as used in JWT claims and authorization policies.</summary>
public static class Roles
{
    public const string Admin = nameof(UserRole.Admin);
    public const string Doctor = nameof(UserRole.Doctor);
    public const string Patient = nameof(UserRole.Patient);
}
