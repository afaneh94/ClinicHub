using ClinicHub.Api.Features.Scheduling;

namespace ClinicHub.Tests.Scheduling;

public class SetMyAvailabilityValidatorTests
{
    private readonly SetMyAvailability.Validator _validator = new();

    private static AvailabilityWindowDto Window(DayOfWeek day, int startHour, int endHour, int slot = 30) =>
        new(day, new TimeOnly(startHour, 0), new TimeOnly(endHour, 0), slot);

    [Fact]
    public void Accepts_non_overlapping_windows()
    {
        var request = new SetMyAvailability.Request([Window(DayOfWeek.Monday, 9, 12), Window(DayOfWeek.Monday, 12, 16)]);

        Assert.True(_validator.Validate(request).IsValid);
    }

    [Fact]
    public void Rejects_overlapping_windows_on_the_same_day()
    {
        var request = new SetMyAvailability.Request([Window(DayOfWeek.Monday, 9, 12), Window(DayOfWeek.Monday, 11, 14)]);

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("overlap"));
    }

    [Fact]
    public void Rejects_end_before_start_and_window_shorter_than_one_slot()
    {
        var request = new SetMyAvailability.Request([Window(DayOfWeek.Tuesday, 12, 9), Window(DayOfWeek.Wednesday, 9, 10, slot: 90)]);

        var result = _validator.Validate(request);

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("End time must be after start time"));
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("at least one slot"));
    }
}
