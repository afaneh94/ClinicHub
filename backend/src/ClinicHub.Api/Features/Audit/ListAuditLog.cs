using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Audit;

public sealed record AuditLogEntryDto(
    long Id,
    DateTime OccurredAtUtc,
    int? UserId,
    string? UserName,
    string? UserRole,
    string Action,
    string EntityType,
    string? EntityId,
    string? Details,
    string? CorrelationId);

/// <summary>Admin view of the audit trail, newest first, with simple filters and paging.</summary>
public static class ListAuditLog
{
    public sealed record Query(string? Action, int? UserId, DateOnly? From, DateOnly? To, int Page = 1, int PageSize = 25);

    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<PagedResult<AuditLogEntryDto>> HandleAsync(Query query, CancellationToken ct)
        {
            var page = Math.Max(1, query.Page);
            var pageSize = Math.Clamp(query.PageSize, 1, 100);

            var entries = db.AuditLog.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(query.Action))
            {
                entries = entries.Where(e => e.Action == query.Action);
            }
            if (query.UserId is { } userId)
            {
                entries = entries.Where(e => e.UserId == userId);
            }
            if (query.From is { } from)
            {
                var fromUtc = from.ToDateTime(TimeOnly.MinValue);
                entries = entries.Where(e => e.OccurredAtUtc >= fromUtc);
            }
            if (query.To is { } to)
            {
                var toExclusive = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
                entries = entries.Where(e => e.OccurredAtUtc < toExclusive);
            }

            var total = await entries.CountAsync(ct);
            var items = await entries
                .OrderByDescending(e => e.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(e => new AuditLogEntryDto(
                    e.Id,
                    e.OccurredAtUtc,
                    e.UserId,
                    db.Users.Where(u => u.Id == e.UserId).Select(u => u.FullName).FirstOrDefault(),
                    e.UserRole,
                    e.Action,
                    e.EntityType,
                    e.EntityId,
                    e.Details,
                    e.CorrelationId))
                .ToListAsync(ct);

            return new PagedResult<AuditLogEntryDto>(items, page, pageSize, total);
        }
    }
}
