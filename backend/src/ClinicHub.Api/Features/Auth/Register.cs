using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Auth;

/// <summary>Patient self-registration. Doctor and admin accounts are created by an admin.</summary>
public static class Register
{
    public sealed record Request(string Email, string Password, string FullName, string? PhoneNumber);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(256);
            RuleFor(r => r.FullName).NotEmpty().MaximumLength(150);
            RuleFor(r => r.PhoneNumber).MaximumLength(30);
            RuleFor(r => r.Password).ApplyPasswordPolicy();
        }
    }

    public sealed class Handler(
        ClinicHubDbContext db,
        IPasswordService passwords,
        ITokenService tokens,
        IClinicClock clock) : IHandler
    {
        public async Task<AuthResponse> HandleAsync(Request request, CancellationToken ct)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            if (await db.Users.AnyAsync(u => u.Email == email, ct))
            {
                throw new ConflictException("An account with this email already exists.");
            }

            var user = new User
            {
                Email = email,
                FullName = request.FullName.Trim(),
                PhoneNumber = request.PhoneNumber?.Trim(),
                Role = UserRole.Patient,
                CreatedAtUtc = clock.UtcNow
            };
            user.PasswordHash = passwords.Hash(user, request.Password);

            db.Users.Add(user);
            await db.SaveChangesAsync(ct);

            var token = tokens.CreateToken(user, doctorId: null);
            return new AuthResponse(token.AccessToken, token.ExpiresAtUtc,
                new UserDto(user.Id, user.Email, user.FullName, user.Role.ToString(), null));
        }
    }
}

public static class PasswordRules
{
    public static IRuleBuilderOptions<T, string> ApplyPasswordPolicy<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(8)
            .MaximumLength(100)
            .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain a digit.");
}
