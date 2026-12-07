using ClinicHub.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace ClinicHub.Api.Common.Auth;

/// <summary>Thin wrapper over ASP.NET Core Identity's PBKDF2 password hasher (no full Identity stack needed).</summary>
public interface IPasswordService
{
    string Hash(User user, string password);
    bool Verify(User user, string password);
}

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(User user, string password) => _hasher.HashPassword(user, password);

    public bool Verify(User user, string password) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
