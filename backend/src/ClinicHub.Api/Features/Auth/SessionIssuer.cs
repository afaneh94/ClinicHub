using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Auth;

/// <summary>Issues an access token plus a refresh token (persisted as a hash) for a signed-in user.</summary>
public sealed class SessionIssuer(ClinicHubDbContext db, ITokenService tokens, IClinicClock clock)
{
    /// <summary>Adds the refresh token to the context; the caller's SaveChanges persists it.</summary>
    public AuthResponse Issue(User user, int? doctorId, Guid familyId)
    {
        var access = tokens.CreateAccessToken(user, doctorId);
        var refresh = tokens.CreateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            User = user,
            FamilyId = familyId,
            TokenHash = refresh.Hash,
            CreatedAtUtc = clock.UtcNow,
            ExpiresAtUtc = refresh.ExpiresAtUtc
        });

        return new AuthResponse(access.AccessToken, access.ExpiresAtUtc, refresh.Token, refresh.ExpiresAtUtc,
            new UserDto(user.Id, user.Email, user.FullName, user.Role.ToString(), doctorId));
    }
}
