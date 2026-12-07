using System.ComponentModel.DataAnnotations;

namespace ClinicHub.Api.Common.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>HMAC-SHA256 key. Supplied via user-secrets / environment (Jwt__SigningKey), never committed.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Short-lived: a stolen access token is only useful until it expires (it cannot be revoked).</summary>
    [Range(1, 120)]
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Sliding lifetime of a refresh token; every rotation issues a new one with a fresh lifetime.</summary>
    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 7;
}
