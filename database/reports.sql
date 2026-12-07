/*
    ClinicHub - reporting objects and example queries (SQL Server 2016+)

    Run after schema.sql (or after the API has applied its EF Core migrations):
        sqlcmd -S "(localdb)\MSSQLLocalDB" -d ClinicHubDb -i database/reports.sql

    The script is idempotent: objects use CREATE OR ALTER, so it can be re-run safely.

    Notes
    - Appointment times are clinic-local wall-clock times stored in datetime2 (see the root README).
    - Doctor availability stores DayOfWeek as .NET's System.DayOfWeek (0 = Sunday ... 6 = Saturday).
      dbo.fn_DotNetDayOfWeek below computes the same number independently of @@DATEFIRST.
*/
SET NOCOUNT ON;
GO

/* ---------------------------------------------------------------------------------------------
   Helper: .NET-compatible day of week (0 = Sunday), independent of SET DATEFIRST.
   1900-01-07 was a Sunday.
--------------------------------------------------------------------------------------------- */
CREATE OR ALTER FUNCTION dbo.fn_DotNetDayOfWeek (@Date date)
RETURNS tinyint
WITH SCHEMABINDING
AS
BEGIN
    RETURN CAST(DATEDIFF(DAY, CAST('19000107' AS date), @Date) % 7 AS tinyint);
END;
GO

/* ---------------------------------------------------------------------------------------------
   View: one denormalised row per appointment - the base for ad-hoc reporting and BI tools.
--------------------------------------------------------------------------------------------- */
CREATE OR ALTER VIEW dbo.vw_AppointmentDetails
AS
SELECT
    a.Id                                    AS AppointmentId,
    a.StartTime,
    a.EndTime,
    CAST(a.StartTime AS date)               AS AppointmentDate,
    DATEPART(HOUR, a.StartTime)             AS StartHour,
    DATEDIFF(MINUTE, a.StartTime, a.EndTime) AS DurationMinutes,
    a.Status,
    a.Reason,
    d.Id                                    AS DoctorId,
    du.FullName                             AS DoctorName,
    s.Id                                    AS SpecialtyId,
    s.Name                                  AS SpecialtyName,
    p.Id                                    AS PatientId,
    p.FullName                              AS PatientName,
    a.CreatedAtUtc,
    a.CancelledAtUtc
FROM dbo.Appointments a
JOIN dbo.Doctors      d  ON d.Id  = a.DoctorId
JOIN dbo.Users        du ON du.Id = d.UserId
JOIN dbo.Specialties  s  ON s.Id  = d.SpecialtyId
JOIN dbo.Users        p  ON p.Id  = a.PatientId;
GO

/* ---------------------------------------------------------------------------------------------
   Inline table-valued function: doctor utilisation for a date range.
   Capacity = bookable minutes from the weekly availability on each date (minus time off);
   Booked   = minutes of non-cancelled appointments.
   Uses a tally-table CTE to expand the date range (no recursion, so usable in an inline TVF).
--------------------------------------------------------------------------------------------- */
CREATE OR ALTER FUNCTION dbo.fn_DoctorUtilization (@From date, @To date)
RETURNS TABLE
AS
RETURN
WITH Digits AS (
    SELECT n FROM (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9)) AS v(n)
),
Tally AS (  -- 0..999 days
    SELECT a.n + b.n * 10 + c.n * 100 AS n
    FROM Digits a CROSS JOIN Digits b CROSS JOIN Digits c
),
Calendar AS (
    SELECT DATEADD(DAY, t.n, @From) AS CalendarDate
    FROM Tally t
    WHERE t.n <= DATEDIFF(DAY, @From, @To)
),
Capacity AS (
    SELECT
        av.DoctorId,
        SUM((DATEDIFF(MINUTE, av.StartTime, av.EndTime) / av.SlotMinutes) * av.SlotMinutes) AS CapacityMinutes
    FROM Calendar c
    JOIN dbo.DoctorAvailability av
        ON av.DayOfWeek = dbo.fn_DotNetDayOfWeek(c.CalendarDate)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.DoctorTimeOff t
        WHERE t.DoctorId = av.DoctorId AND c.CalendarDate BETWEEN t.StartDate AND t.EndDate)
    GROUP BY av.DoctorId
),
Booked AS (
    SELECT
        a.DoctorId,
        SUM(DATEDIFF(MINUTE, a.StartTime, a.EndTime)) AS BookedMinutes,
        COUNT(*) AS Appointments
    FROM dbo.Appointments a
    WHERE a.Status <> N'Cancelled'
      AND a.StartTime >= CAST(@From AS datetime2)
      AND a.StartTime <  DATEADD(DAY, 1, CAST(@To AS datetime2))
    GROUP BY a.DoctorId
)
SELECT
    d.Id                                AS DoctorId,
    u.FullName                          AS DoctorName,
    COALESCE(c.CapacityMinutes, 0)      AS CapacityMinutes,
    COALESCE(b.BookedMinutes, 0)        AS BookedMinutes,
    COALESCE(b.Appointments, 0)         AS Appointments,
    CAST(COALESCE(b.BookedMinutes, 0) * 100.0 / NULLIF(c.CapacityMinutes, 0) AS decimal(5, 1)) AS UtilizationPercent
FROM dbo.Doctors d
JOIN dbo.Users u ON u.Id = d.UserId
LEFT JOIN Capacity c ON c.DoctorId = d.Id
LEFT JOIN Booked   b ON b.DoctorId = d.Id;
GO

/* ---------------------------------------------------------------------------------------------
   Stored procedure: no-show report for a period.
   Result set 1: per specialty no-show rate.
   Result set 2: patients with repeated no-shows, ranked (window functions).
--------------------------------------------------------------------------------------------- */
CREATE OR ALTER PROCEDURE dbo.usp_NoShowReport
    @From date,
    @To   date,
    @MinNoShows int = 2
AS
BEGIN
    SET NOCOUNT ON;

    IF @From > @To
        THROW 50001, '@From must be on or before @To.', 1;

    DECLARE @FromDt datetime2 = @From,
            @ToDt   datetime2 = DATEADD(DAY, 1, CAST(@To AS datetime2));

    -- 1) No-show rate per specialty (only appointments that have an outcome)
    SELECT
        v.SpecialtyName,
        SUM(CASE WHEN v.Status = N'Completed' THEN 1 ELSE 0 END) AS Completed,
        SUM(CASE WHEN v.Status = N'NoShow'    THEN 1 ELSE 0 END) AS NoShows,
        CAST(100.0 * SUM(CASE WHEN v.Status = N'NoShow' THEN 1 ELSE 0 END)
             / NULLIF(COUNT(*), 0) AS decimal(5, 1))             AS NoShowRatePercent
    FROM dbo.vw_AppointmentDetails v
    WHERE v.Status IN (N'Completed', N'NoShow')
      AND v.StartTime >= @FromDt AND v.StartTime < @ToDt
    GROUP BY v.SpecialtyName
    ORDER BY NoShowRatePercent DESC;

    -- 2) Patients with repeated no-shows
    WITH PatientOutcomes AS (
        SELECT
            v.PatientId,
            v.PatientName,
            COUNT(*)                                                  AS Visits,
            SUM(CASE WHEN v.Status = N'NoShow' THEN 1 ELSE 0 END)     AS NoShows,
            MAX(CASE WHEN v.Status = N'NoShow' THEN v.StartTime END)  AS LastNoShow
        FROM dbo.vw_AppointmentDetails v
        WHERE v.Status IN (N'Completed', N'NoShow')
          AND v.StartTime >= @FromDt AND v.StartTime < @ToDt
        GROUP BY v.PatientId, v.PatientName
    )
    SELECT
        DENSE_RANK() OVER (ORDER BY po.NoShows DESC)          AS [Rank],
        po.PatientId,
        po.PatientName,
        po.Visits,
        po.NoShows,
        CAST(100.0 * po.NoShows / po.Visits AS decimal(5, 1)) AS NoShowRatePercent,
        po.LastNoShow
    FROM PatientOutcomes po
    WHERE po.NoShows >= @MinNoShows
    ORDER BY [Rank], po.PatientName;
END;
GO

/* =============================================================================================
   Example reporting queries
   ============================================================================================= */

DECLARE @From date = DATEADD(DAY, -30, CAST(SYSDATETIME() AS date)),
        @To   date = DATEADD(DAY,  14, CAST(SYSDATETIME() AS date));

-- 1) Daily volume with a 7-day moving average and running total (window frames)
SELECT
    d.AppointmentDate,
    d.Appointments,
    CAST(AVG(CAST(d.Appointments AS decimal(9, 2))) OVER (
        ORDER BY d.AppointmentDate ROWS BETWEEN 6 PRECEDING AND CURRENT ROW) AS decimal(9, 2)) AS MovingAvg7Days,
    SUM(d.Appointments) OVER (ORDER BY d.AppointmentDate ROWS UNBOUNDED PRECEDING)           AS RunningTotal
FROM (
    SELECT AppointmentDate, COUNT(*) AS Appointments
    FROM dbo.vw_AppointmentDetails
    WHERE Status <> N'Cancelled' AND AppointmentDate BETWEEN @From AND @To
    GROUP BY AppointmentDate
) AS d
ORDER BY d.AppointmentDate;

-- 2) Busiest hour per weekday (heatmap source) - CTE + ROW_NUMBER to pick the peak hour
WITH HourLoad AS (
    SELECT
        DATENAME(WEEKDAY, StartTime)        AS WeekdayName,
        dbo.fn_DotNetDayOfWeek(AppointmentDate) AS WeekdayNumber,
        StartHour,
        COUNT(*)                            AS Appointments
    FROM dbo.vw_AppointmentDetails
    WHERE Status <> N'Cancelled' AND AppointmentDate BETWEEN @From AND @To
    GROUP BY DATENAME(WEEKDAY, StartTime), dbo.fn_DotNetDayOfWeek(AppointmentDate), StartHour
),
Ranked AS (
    SELECT *, ROW_NUMBER() OVER (PARTITION BY WeekdayNumber ORDER BY Appointments DESC, StartHour) AS rn
    FROM HourLoad
)
SELECT WeekdayName, StartHour AS PeakHour, Appointments
FROM Ranked
WHERE rn = 1
ORDER BY WeekdayNumber;

-- 3) Days between consecutive visits per patient (LAG) - useful for follow-up adherence
SELECT TOP (20)
    PatientName,
    AppointmentDate,
    DoctorName,
    LAG(AppointmentDate) OVER (PARTITION BY PatientId ORDER BY StartTime) AS PreviousVisit,
    DATEDIFF(DAY,
        LAG(AppointmentDate) OVER (PARTITION BY PatientId ORDER BY StartTime),
        AppointmentDate)                                                  AS DaysSincePreviousVisit
FROM dbo.vw_AppointmentDetails
WHERE Status = N'Completed'
ORDER BY PatientName, StartTime;

-- 4) Each doctor's share of its specialty's workload (windowed SUM over a partition)
SELECT
    SpecialtyName,
    DoctorName,
    COUNT(*) AS Appointments,
    CAST(100.0 * COUNT(*) / SUM(COUNT(*)) OVER (PARTITION BY SpecialtyName) AS decimal(5, 1)) AS ShareOfSpecialtyPercent
FROM dbo.vw_AppointmentDetails
WHERE Status <> N'Cancelled' AND AppointmentDate BETWEEN @From AND @To
GROUP BY SpecialtyName, DoctorName
ORDER BY SpecialtyName, Appointments DESC;

-- 5) Utilisation per doctor (inline TVF)
SELECT * FROM dbo.fn_DoctorUtilization(@From, @To) ORDER BY UtilizationPercent DESC;

-- 6) No-show report (stored procedure)
EXEC dbo.usp_NoShowReport @From = @From, @To = @To, @MinNoShows = 2;
GO
