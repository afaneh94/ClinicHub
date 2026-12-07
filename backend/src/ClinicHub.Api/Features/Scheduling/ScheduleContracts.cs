namespace ClinicHub.Api.Features.Scheduling;

public sealed record AvailabilityWindowDto(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime, int SlotMinutes);

public sealed record TimeOffDto(int Id, DateOnly StartDate, DateOnly EndDate, string? Reason);
