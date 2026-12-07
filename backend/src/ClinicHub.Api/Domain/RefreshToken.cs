namespace ClinicHub.Api.Domain;

/// <summary>
/// A long-lived, single-use credential that can be exchanged for a new access token.
/// Only a SHA-256 hash of the token is stored. Tokens issued by rotating each other share a
/// <see cref="FamilyId"/> (one per sign-in), so a replayed token can revoke the whole session.
/// </summary>
public class RefreshToken
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public Guid FamilyId { get; set; }

    /// <summary>Hex-encoded SHA-256 of the opaque token handed to the client.</summary>
    public required string TokenHash { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Rotated, Logout, ReuseDetected or AccountDeactivated.</summary>
    public string? RevocationReason { get; set; }

    public User User { get; set; } = null!;

    public bool IsActive(DateTime utcNow) => RevokedAtUtc is null && ExpiresAtUtc > utcNow;
}

public static class RefreshTokenRevocation
{
    public const string Rotated = nameof(Rotated);
    public const string Logout = nameof(Logout);
    public const string ReuseDetected = nameof(ReuseDetected);
    public const string AccountDeactivated = nameof(AccountDeactivated);
}
