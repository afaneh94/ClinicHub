using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Notifications;

public sealed record NotificationDto(long Id, string Title, string Message, DateTime CreatedAtUtc, bool IsRead);

public static class GetMyNotifications
{
    public sealed record Response(int UnreadCount, IReadOnlyList<NotificationDto> Items);

    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        private const int Take = 20;

        public async Task<Response> HandleAsync(int userId, CancellationToken ct)
        {
            var mine = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
            var unread = await mine.CountAsync(n => n.ReadAtUtc == null, ct);
            var items = await mine
                .OrderByDescending(n => n.Id)
                .Take(Take)
                .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.CreatedAtUtc, n.ReadAtUtc != null))
                .ToListAsync(ct);
            return new Response(unread, items);
        }
    }
}

public static class MarkNotificationsRead
{
    public sealed class Handler(ClinicHubDbContext db, IClinicClock clock) : IHandler
    {
        /// <param name="notificationId">A single notification, or null for all of the user's notifications.</param>
        public async Task HandleAsync(int userId, long? notificationId, CancellationToken ct)
        {
            var now = clock.UtcNow;
            var query = db.Notifications.Where(n => n.UserId == userId && n.ReadAtUtc == null);
            if (notificationId is { } id)
            {
                if (!await db.Notifications.AnyAsync(n => n.Id == id && n.UserId == userId, ct))
                {
                    throw new NotFoundException("Notification", id);
                }
                query = query.Where(n => n.Id == id);
            }

            await query.ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAtUtc, now), ct);
        }
    }
}
