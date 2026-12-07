namespace ClinicHub.Api.Features.Auth;

public sealed record UserDto(int Id, string Email, string FullName, string Role, int? DoctorId);

/// <param name="RefreshToken">Single-use; exchange it at /auth/refresh before it expires. Each use returns a new one.</param>
public sealed record AuthResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    UserDto User);

public sealed record RefreshTokenRequest(string RefreshToken);
