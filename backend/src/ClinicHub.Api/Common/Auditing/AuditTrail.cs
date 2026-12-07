using System.Globalization;
using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Observability;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ClinicHub.Api.Common.Auditing;

public interface IAuditTrail
{
    /// <summary>
    /// Stages an audit entry on the current DbContext. It is persisted by the caller's next
    /// SaveChanges, i.e. atomically with the business change it describes.
    /// </summary>
    void Record(string action, string entityType, object? entityId, string? details = null);
}

public sealed class AuditTrail(ClinicHubDbContext db, IClinicClock clock, IHttpContextAccessor httpContextAccessor) : IAuditTrail
{
    public void Record(string action, string entityType, object? entityId, string? details = null)
    {
        var http = httpContextAccessor.HttpContext;
        var user = http?.User;
        int? userId = int.TryParse(user?.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;

        db.AuditLog.Add(new AuditLogEntry
        {
            OccurredAtUtc = clock.UtcNow,
            UserId = userId,
            UserRole = user?.FindFirstValue(ClinicClaims.Role),
            Action = action,
            EntityType = entityType,
            EntityId = Convert.ToString(entityId, CultureInfo.InvariantCulture),
            Details = details is { Length: > 500 } ? details[..500] : details,
            CorrelationId = http?.GetCorrelationId()
        });
    }
}
