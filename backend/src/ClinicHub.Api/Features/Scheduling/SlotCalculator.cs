namespace ClinicHub.Api.Features.Scheduling;

/// <summary>A recurring weekly working window of a doctor (clinic-local times).</summary>
public sealed record AvailabilityWindow(DayOfWeek DayOfWeek, TimeOnly Start, TimeOnly End, int SlotMinutes);

/// <summary>An inclusive range of blocked dates.</summary>
public sealed record BlockedDateRange(DateOnly Start, DateOnly End)
{
    public bool Covers(DateOnly date) => date >= Start && date <= End;
}

/// <summary>An existing, non-cancelled appointment occupying [Start, End).</summary>
public sealed record BookedInterval(DateTime Start, DateTime End);

/// <summary>A bookable slot [Start, End) in clinic-local time.</summary>
public sealed record TimeSlot(DateTime Start, DateTime End);

/// <summary>
/// Pure slot calculation: availability windows for the weekday, minus blocked dates,
/// minus overlapping booked appointments, minus anything not strictly in the future.
/// Has no dependencies on EF, HTTP or the system clock so it can be tested exhaustively.
/// </summary>
public static class SlotCalculator
{
    public static IReadOnlyList<TimeSlot> GetAvailableSlots(
        DateOnly date,
        IEnumerable<AvailabilityWindow> windows,
        IEnumerable<BlockedDateRange> blockedDates,
        IEnumerable<BookedInterval> booked,
        DateTime now)
    {
        if (blockedDates.Any(range => range.Covers(date)))
        {
            return [];
        }

        var bookedList = booked as IReadOnlyCollection<BookedInterval> ?? booked.ToList();
        var slots = new SortedDictionary<DateTime, TimeSlot>();

        foreach (var window in windows.Where(w => w.DayOfWeek == date.DayOfWeek))
        {
            foreach (var slot in GenerateSlots(date, window))
            {
                if (slot.Start <= now)
                {
                    continue;
                }

                if (bookedList.Any(b => Overlaps(slot.Start, slot.End, b.Start, b.End)))
                {
                    continue;
                }

                // Overlapping windows on the same day must not produce duplicate start times.
                slots.TryAdd(slot.Start, slot);
            }
        }

        return slots.Values.ToList();
    }

    /// <summary>Splits a window into back-to-back slots; a trailing remainder shorter than a slot is dropped.</summary>
    public static IEnumerable<TimeSlot> GenerateSlots(DateOnly date, AvailabilityWindow window)
    {
        if (window.SlotMinutes <= 0 || window.End <= window.Start)
        {
            yield break;
        }

        var length = TimeSpan.FromMinutes(window.SlotMinutes);
        var windowEnd = date.ToDateTime(window.End);

        for (var start = date.ToDateTime(window.Start); start + length <= windowEnd; start += length)
        {
            yield return new TimeSlot(start, start + length);
        }
    }

    public static bool Overlaps(DateTime startA, DateTime endA, DateTime startB, DateTime endB) =>
        startA < endB && startB < endA;
}
