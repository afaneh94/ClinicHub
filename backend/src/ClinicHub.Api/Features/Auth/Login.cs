using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Auth;

public static class Login
{
    public sealed record Request(string Email, string Password);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(r => r.Email).NotEmpty().EmailAddress();
            RuleFor(r => r.Password).NotEmpty();
        }
    }

    public sealed class Handler(ClinicHubDbContext db, IPasswordService passwords, SessionIssuer sessions) : IHandler
    {
        public async Task<AuthResponse> HandleAsync(Request request, CancellationToken ct)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await db.Users
                .Include(u => u.DoctorProfile)
                .FirstOrDefaultAsync(u => u.Email == email, ct);

            // Same message for unknown email and wrong password to avoid account enumeration.
            if (user is null || !passwords.Verify(user, request.Password))
            {
                throw new UnauthorizedException("Invalid email or password.");
            }

            if (user.DoctorProfile is { IsActive: false })
            {
                throw new ForbiddenException("This doctor account is deactivated.");
            }

            var session = sessions.Issue(user, user.DoctorProfile?.Id, familyId: Guid.NewGuid());
            await db.SaveChangesAsync(ct);
            return session;
        }
    }
}
