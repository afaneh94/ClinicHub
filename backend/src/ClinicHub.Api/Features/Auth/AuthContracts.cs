namespace ClinicHub.Api.Features.Auth;

public sealed record UserDto(int Id, string Email, string FullName, string Role, int? DoctorId);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);
