using System.Security.Claims;
using ClinicHub.Api.Common.Errors;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ClinicHub.Api.Common.Auth;

public static class ClinicClaims
{
    public const string Role = "role";
    public const string DoctorId = "doctor_id";
}

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new UnauthorizedException("The access token does not identify a user.");

    /// <summary>Returns the doctor profile id for a Doctor principal; throws for other roles.</summary>
    public static int GetDoctorId(this ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(ClinicClaims.DoctorId), out var id)
            ? id
            : throw new ForbiddenException("Only doctors can perform this action.");
}
