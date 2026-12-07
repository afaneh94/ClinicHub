using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Handlers;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Data;
using Dapper;

namespace ClinicHub.Api.Features.Dashboard;

/// <summary>
/// Read-heavy reporting slice. Uses Dapper with hand-written SQL (one round trip via QueryMultiple)
/// instead of EF Core: aggregation queries are clearer in SQL and need no change tracking.
/// </summary>
public static class GetDashboardStats
{
    public sealed record Summary(
        int TotalAppointments,
        int Scheduled,
        int Completed,
        int Cancelled,
        int NoShow,
        decimal NoShowRate,
        int ActiveDoctors,
        int Patients,
        int UpcomingNext7Days);

    public sealed record DailyCount(DateTime Day, int Total, int Scheduled, int Completed, int Cancelled, int NoShow);

    public sealed record DoctorLoad(int DoctorId, string DoctorName, string SpecialtyName, int Appointments, int Completed, int NoShow, decimal NoShowRate);

    public sealed record Response(DateOnly From, DateOnly To, Summary Summary, IReadOnlyList<DailyCount> PerDay, IReadOnlyList<DoctorLoad> BusiestDoctors);

    private const string Sql = """
        -- 1) Summary for the period
        SELECT
            COUNT(*)                                                    AS TotalAppointments,
            COALESCE(SUM(CASE WHEN a.Status = N'Scheduled' THEN 1 ELSE 0 END), 0) AS Scheduled,
            COALESCE(SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END), 0) AS Completed,
            COALESCE(SUM(CASE WHEN a.Status = N'Cancelled' THEN 1 ELSE 0 END), 0) AS Cancelled,
            COALESCE(SUM(CASE WHEN a.Status = N'NoShow'    THEN 1 ELSE 0 END), 0) AS NoShow,
            CAST(COALESCE(
                SUM(CASE WHEN a.Status = N'NoShow' THEN 1.0 ELSE 0 END)
                / NULLIF(SUM(CASE WHEN a.Status IN (N'Completed', N'NoShow') THEN 1 ELSE 0 END), 0), 0) AS decimal(5, 4)) AS NoShowRate,
            (SELECT COUNT(*) FROM dbo.Doctors WHERE IsActive = 1)       AS ActiveDoctors,
            (SELECT COUNT(*) FROM dbo.Users WHERE Role = N'Patient')    AS Patients,
            (SELECT COUNT(*) FROM dbo.Appointments
              WHERE Status = N'Scheduled' AND StartTime >= @Now AND StartTime < DATEADD(DAY, 7, @Now)) AS UpcomingNext7Days
        FROM dbo.Appointments a
        WHERE a.StartTime >= @From AND a.StartTime < @ToExclusive;

        -- 2) Appointments per day and status
        SELECT
            CAST(CAST(a.StartTime AS date) AS datetime2) AS Day,
            COUNT(*) AS Total,
            SUM(CASE WHEN a.Status = N'Scheduled' THEN 1 ELSE 0 END) AS Scheduled,
            SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END) AS Completed,
            SUM(CASE WHEN a.Status = N'Cancelled' THEN 1 ELSE 0 END) AS Cancelled,
            SUM(CASE WHEN a.Status = N'NoShow'    THEN 1 ELSE 0 END) AS NoShow
        FROM dbo.Appointments a
        WHERE a.StartTime >= @From AND a.StartTime < @ToExclusive
        GROUP BY CAST(a.StartTime AS date)
        ORDER BY Day;

        -- 3) Busiest doctors (non-cancelled appointments)
        SELECT TOP (@Top)
            d.Id AS DoctorId,
            u.FullName AS DoctorName,
            s.Name AS SpecialtyName,
            COUNT(*) AS Appointments,
            SUM(CASE WHEN a.Status = N'Completed' THEN 1 ELSE 0 END) AS Completed,
            SUM(CASE WHEN a.Status = N'NoShow' THEN 1 ELSE 0 END) AS NoShow,
            CAST(COALESCE(
                SUM(CASE WHEN a.Status = N'NoShow' THEN 1.0 ELSE 0 END)
                / NULLIF(SUM(CASE WHEN a.Status IN (N'Completed', N'NoShow') THEN 1 ELSE 0 END), 0), 0) AS decimal(5, 4)) AS NoShowRate
        FROM dbo.Appointments a
        JOIN dbo.Doctors d ON d.Id = a.DoctorId
        JOIN dbo.Users u ON u.Id = d.UserId
        JOIN dbo.Specialties s ON s.Id = d.SpecialtyId
        WHERE a.Status <> N'Cancelled' AND a.StartTime >= @From AND a.StartTime < @ToExclusive
        GROUP BY d.Id, u.FullName, s.Name
        ORDER BY Appointments DESC, DoctorName;
        """;

    public sealed class Handler(IDbConnectionFactory connections, IClinicClock clock) : IHandler
    {
        public async Task<Response> HandleAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
        {
            var toDate = to ?? clock.Today.AddDays(7);
            var fromDate = from ?? toDate.AddDays(-29);
            if (fromDate > toDate)
            {
                throw new BusinessRuleException("'from' must be on or before 'to'.");
            }
            if (toDate.DayNumber - fromDate.DayNumber > 366)
            {
                throw new BusinessRuleException("The reporting period cannot exceed one year.");
            }

            await using var connection = await connections.OpenConnectionAsync(ct);
            var parameters = new
            {
                From = fromDate.ToDateTime(TimeOnly.MinValue),
                ToExclusive = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue),
                Now = clock.Now,
                Top = 5
            };

            await using var results = await connection.QueryMultipleAsync(new CommandDefinition(Sql, parameters, cancellationToken: ct));
            var summary = await results.ReadSingleAsync<Summary>();
            var perDay = (await results.ReadAsync<DailyCount>()).ToList();
            var busiest = (await results.ReadAsync<DoctorLoad>()).ToList();

            return new Response(fromDate, toDate, summary, perDay, busiest);
        }
    }
}
