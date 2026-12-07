using ClinicHub.Api.Features.Scheduling;

namespace ClinicHub.Tests.Scheduling;

public class SlotCalculatorTests
{
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateTime LongAgo = new(2000, 1, 1);

    private static readonly AvailabilityWindow MondayMorning =
        new(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0), 30);

    private static DateTime At(int hour, int minute = 0) => Monday.ToDateTime(new TimeOnly(hour, minute));

    private static IReadOnlyList<TimeSlot> Calculate(
        IEnumerable<AvailabilityWindow>? windows = null,
        IEnumerable<BlockedDateRange>? blocked = null,
        IEnumerable<BookedInterval>? booked = null,
        DateTime? now = null,
        DateOnly? date = null) =>
        SlotCalculator.GetAvailableSlots(date ?? Monday, windows ?? [MondayMorning], blocked ?? [], booked ?? [], now ?? LongAgo);

    [Fact]
    public void Splits_window_into_back_to_back_slots()
    {
        var slots = Calculate();

        Assert.Equal(6, slots.Count);
        Assert.Equal(At(9), slots[0].Start);
        Assert.Equal(At(9, 30), slots[0].End);
        Assert.Equal(At(11, 30), slots[^1].Start);
        Assert.Equal(At(12), slots[^1].End);
        Assert.All(slots.Zip(slots.Skip(1)), pair => Assert.Equal(pair.First.End, pair.Second.Start));
    }

    [Fact]
    public void Drops_trailing_remainder_shorter_than_a_slot()
    {
        var window = new AvailabilityWindow(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(10, 45), 30);

        var slots = Calculate(windows: [window]);

        Assert.Equal([At(9), At(9, 30), At(10)], slots.Select(s => s.Start));
    }

    [Fact]
    public void Returns_nothing_on_a_day_without_availability()
    {
        var slots = Calculate(date: Monday.AddDays(1)); // Tuesday

        Assert.Empty(slots);
    }

    [Theory]
    [InlineData(0, 0)]   // single-day block on the date
    [InlineData(-3, 0)]  // range ending on the date (inclusive end)
    [InlineData(0, 4)]   // range starting on the date (inclusive start)
    [InlineData(-1, 1)]  // range spanning the date
    public void Returns_nothing_when_date_is_blocked(int startOffset, int endOffset)
    {
        var blocked = new BlockedDateRange(Monday.AddDays(startOffset), Monday.AddDays(endOffset));

        Assert.Empty(Calculate(blocked: [blocked]));
    }

    [Fact]
    public void Ignores_time_off_on_other_dates()
    {
        var blocked = new BlockedDateRange(Monday.AddDays(1), Monday.AddDays(3));

        Assert.Equal(6, Calculate(blocked: [blocked]).Count);
    }

    [Fact]
    public void Excludes_booked_slots()
    {
        var booked = new[] { new BookedInterval(At(9, 30), At(10)), new BookedInterval(At(11), At(11, 30)) };

        var slots = Calculate(booked: booked);

        Assert.Equal([At(9), At(10), At(10, 30), At(11, 30)], slots.Select(s => s.Start));
    }

    [Fact]
    public void Excludes_every_slot_partially_overlapped_by_a_booking()
    {
        // e.g. an appointment booked before the doctor changed slot length from 15 to 30 minutes
        var booked = new BookedInterval(At(9, 15), At(9, 45));

        var slots = Calculate(booked: [booked]);

        Assert.DoesNotContain(slots, s => s.Start == At(9) || s.Start == At(9, 30));
        Assert.Equal(4, slots.Count);
    }

    [Fact]
    public void Booking_that_ends_exactly_at_slot_start_does_not_block_it()
    {
        var booked = new BookedInterval(At(8, 30), At(9));

        Assert.Equal(At(9), Calculate(booked: [booked])[0].Start);
    }

    [Fact]
    public void Excludes_slots_that_have_started_or_are_starting_now()
    {
        var slots = Calculate(now: At(10)); // 10:00 slot starts exactly "now"

        Assert.Equal([At(10, 30), At(11), At(11, 30)], slots.Select(s => s.Start));
    }

    [Fact]
    public void Returns_nothing_for_a_past_date()
    {
        Assert.Empty(Calculate(now: At(8).AddDays(7)));
    }

    [Fact]
    public void Merges_multiple_windows_in_chronological_order_without_duplicates()
    {
        var afternoon = new AvailabilityWindow(DayOfWeek.Monday, new TimeOnly(14, 0), new TimeOnly(15, 0), 20);
        var overlappingMorning = new AvailabilityWindow(DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(12, 0), 30);

        var slots = Calculate(windows: [afternoon, MondayMorning, overlappingMorning]);

        Assert.Equal(9, slots.Count); // 6 morning + 3 afternoon, 11:00/11:30 not duplicated
        Assert.Equal(slots.OrderBy(s => s.Start).Select(s => s.Start), slots.Select(s => s.Start));
        Assert.Equal(At(14, 40), slots[^1].Start);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-15)]
    public void Invalid_slot_length_yields_no_slots(int slotMinutes)
    {
        var window = MondayMorning with { SlotMinutes = slotMinutes };

        Assert.Empty(Calculate(windows: [window]));
    }
}
