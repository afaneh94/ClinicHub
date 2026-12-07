using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Auth;

public static class GetCurrentUser
{
    public sealed class Handler(ClinicHubDbContext db) : IHandler
    {
        public async Task<UserDto> HandleAsync(int userId, CancellationToken ct) =>
            await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new UserDto(u.Id, u.Email, u.FullName, u.Role.ToString(),
                    u.DoctorProfile != null ? u.DoctorProfile.Id : null))
                .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("User", userId);
    }
}
