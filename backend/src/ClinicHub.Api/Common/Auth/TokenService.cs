using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ClinicHub.Api.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ClinicHub.Api.Common.Auth;

public sealed record IssuedToken(string AccessToken, DateTime ExpiresAtUtc);

/// <summary>An opaque refresh token for the client plus the hash that is persisted.</summary>
public sealed record NewRefreshToken(string Token, string Hash, DateTime ExpiresAtUtc);

public interface ITokenService
{
    IssuedToken CreateAccessToken(User user, int? doctorId);

    NewRefreshToken CreateRefreshToken();
}

public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider timeProvider) : ITokenService
{
    private readonly JwtOptions _options = options.Value;

    public IssuedToken CreateAccessToken(User user, int? doctorId)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new Dictionary<string, object>
        {
            [JwtRegisteredClaimNames.Sub] = user.Id.ToString(CultureInfo.InvariantCulture),
            [JwtRegisteredClaimNames.Email] = user.Email,
            [JwtRegisteredClaimNames.Name] = user.FullName,
            [ClinicClaims.Role] = user.Role.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N")
        };
        if (doctorId is not null)
        {
            claims[ClinicClaims.DoctorId] = doctorId.Value.ToString(CultureInfo.InvariantCulture);
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(CreateSigningKey(_options.SigningKey), SecurityAlgorithms.HmacSha256)
        };

        return new IssuedToken(new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }

    public NewRefreshToken CreateRefreshToken()
    {
        // 256 bits from the OS CSPRNG; base64url so it travels safely in JSON and headers.
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var expires = timeProvider.GetUtcNow().UtcDateTime.AddDays(_options.RefreshTokenDays);
        return new NewRefreshToken(token, HashRefreshToken(token), expires);
    }

    /// <summary>
    /// SHA-256 is sufficient here (unlike passwords): the token is 256 bits of randomness, so there is
    /// nothing to brute-force, and a fast hash keeps lookups by hash cheap.
    /// </summary>
    public static string HashRefreshToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static SymmetricSecurityKey CreateSigningKey(string key) => new(Encoding.UTF8.GetBytes(key));
}
