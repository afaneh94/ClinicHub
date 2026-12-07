using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Auth;

/// <summary>
/// Exchanges a refresh token for a new access + refresh token pair (rotation). Presenting a token that
/// was already used is treated as theft: the whole token family (the sign-in session) is revoked, so
/// both the attacker and the legitimate user have to sign in again. See docs/adr/0006-refresh-tokens.md.
/// </summary>
public static class RefreshSession
{
    public sealed class Validator : AbstractValidator<RefreshTokenRequest>
    {
        public Validator() => RuleFor(r => r.RefreshToken).NotEmpty().MaximumLength(200);
    }

    public sealed class Handler(
        ClinicHubDbContext db,
        SessionIssuer sessions,
        IClinicClock clock,
        IAuditTrail audit,
        ILogger<Handler> logger) : IHandler
    {
        private const string InvalidToken = "The refresh token is invalid or has expired. Please sign in again.";

        public async Task<AuthResponse> HandleAsync(RefreshTokenRequest request, CancellationToken ct)
        {
            var now = clock.UtcNow;
            var hash = TokenService.HashRefreshToken(request.RefreshToken);

            var token = await db.RefreshTokens
                .Include(t => t.User).ThenInclude(u => u.DoctorProfile)
                .FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                ?? throw new UnauthorizedException(InvalidToken);

            if (token.RevokedAtUtc is not null)
            {
                await RevokeFamilyAsync(token, RefreshTokenRevocation.ReuseDetected, ct);
                logger.LogWarning("Refresh token reuse detected for user {UserId}; revoked token family {FamilyId}",
                    token.UserId, token.FamilyId);
                throw new UnauthorizedException(InvalidToken);
            }

            if (token.ExpiresAtUtc <= now)
            {
                throw new UnauthorizedException(InvalidToken);
            }

            if (token.User.DoctorProfile is { IsActive: false })
            {
                await RevokeFamilyAsync(token, RefreshTokenRevocation.AccountDeactivated, ct);
                throw new ForbiddenException("This doctor account is deactivated.");
            }

            // Claim the token with a conditional update: of two concurrent refreshes with the same token,
            // exactly one sees "1 row affected". The loser is indistinguishable from a replay and is
            // treated as one. The claim and the new token are committed together.
            var strategy = db.Database.CreateExecutionStrategy();
            var response = await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);

                var claimed = await db.RefreshTokens
                    .Where(t => t.Id == token.Id && t.RevokedAtUtc == null)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(t => t.RevokedAtUtc, now)
                        .SetProperty(t => t.RevocationReason, RefreshTokenRevocation.Rotated), ct);
                if (claimed == 0)
                {
                    return null;
                }

                var issued = sessions.Issue(token.User, token.User.DoctorProfile?.Id, token.FamilyId);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return issued;
            });

            if (response is null)
            {
                await RevokeFamilyAsync(token, RefreshTokenRevocation.ReuseDetected, ct);
                logger.LogWarning("Concurrent use of refresh token for user {UserId}; revoked token family {FamilyId}",
                    token.UserId, token.FamilyId);
                throw new UnauthorizedException(InvalidToken);
            }

            return response;
        }

        private async Task RevokeFamilyAsync(RefreshToken token, string reason, CancellationToken ct)
        {
            if (reason == RefreshTokenRevocation.ReuseDetected)
            {
                audit.Record(AuditActions.RefreshTokenReuseDetected, nameof(User), token.UserId, $"Token family {token.FamilyId} revoked");
                await db.SaveChangesAsync(ct);
            }

            var now = clock.UtcNow;
            await db.RefreshTokens
                .Where(t => t.FamilyId == token.FamilyId && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAtUtc, now)
                    .SetProperty(t => t.RevocationReason, reason), ct);
        }
    }
}

/// <summary>Signs out the session the refresh token belongs to by revoking its whole family.</summary>
public static class Logout
{
    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock) : IHandler
    {
        /// <remarks>Idempotent and silent for unknown tokens, so it cannot be used to probe for valid ones.</remarks>
        public async Task HandleAsync(RefreshTokenRequest request, CancellationToken ct)
        {
            var hash = TokenService.HashRefreshToken(request.RefreshToken);
            var familyId = await db.RefreshTokens
                .Where(t => t.TokenHash == hash)
                .Select(t => (Guid?)t.FamilyId)
                .FirstOrDefaultAsync(ct);
            if (familyId is null)
            {
                return;
            }

            var now = clock.UtcNow;
            await db.RefreshTokens
                .Where(t => t.FamilyId == familyId && t.RevokedAtUtc == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.RevokedAtUtc, now)
                    .SetProperty(t => t.RevocationReason, RefreshTokenRevocation.Logout), ct);
        }
    }
}
