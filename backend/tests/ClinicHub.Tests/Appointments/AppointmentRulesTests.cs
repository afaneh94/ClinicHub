using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;

namespace ClinicHub.Tests.Appointments;

public class AppointmentRulesTests
{
    private static readonly DateTime Start = new(2026, 12, 7, 10, 0, 0);

    private static Appointment Scheduled(AppointmentStatus status = AppointmentStatus.Scheduled) =>
        new() { StartTime = Start, EndTime = Start.AddMinutes(30), Status = status };

    [Theory]
    [InlineData(121, true)]  // 2h01m before start
    [InlineData(120, false)] // exactly 2h: must be strictly more than the cut-off
    [InlineData(30, false)]
    public void Patient_can_cancel_only_more_than_two_hours_ahead(int minutesBeforeStart, bool expected)
    {
        var now = Start.AddMinutes(-minutesBeforeStart);

        Assert.Equal(expected, AppointmentRules.CanPatientCancel(Scheduled(), now, cutoffHours: 2));
    }

    [Theory]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public void Cannot_cancel_appointment_that_is_not_scheduled(AppointmentStatus status)
    {
        var ex = Assert.Throws<BusinessRuleException>(() =>
            AppointmentRules.EnsureCanCancel(Scheduled(status), Start.AddDays(-1), 2, isAdmin: true));

        Assert.Contains("Only scheduled", ex.Message);
    }

    [Fact]
    public void Admin_may_cancel_inside_the_cutoff_but_not_after_start()
    {
        AppointmentRules.EnsureCanCancel(Scheduled(), Start.AddMinutes(-10), 2, isAdmin: true);

        Assert.Throws<BusinessRuleException>(() =>
            AppointmentRules.EnsureCanCancel(Scheduled(), Start.AddMinutes(1), 2, isAdmin: true));
    }

    [Fact]
    public void Outcome_cannot_be_recorded_before_the_appointment_starts()
    {
        Assert.Throws<BusinessRuleException>(() =>
            AppointmentRules.EnsureCanRecordOutcome(Scheduled(), AppointmentStatus.Completed, Start.AddMinutes(-1)));
    }

    [Fact]
    public void Outcome_cannot_be_recorded_for_cancelled_appointment()
    {
        Assert.Throws<BusinessRuleException>(() =>
            AppointmentRules.EnsureCanRecordOutcome(Scheduled(AppointmentStatus.Cancelled), AppointmentStatus.NoShow, Start.AddHours(1)));
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.NoShow)]
    public void Outcome_can_be_recorded_once_started(AppointmentStatus outcome)
    {
        var ex = Record.Exception(() => AppointmentRules.EnsureCanRecordOutcome(Scheduled(), outcome, Start));

        Assert.Null(ex);
    }

    [Fact]
    public void Outcome_must_be_completed_or_no_show()
    {
        Assert.Throws<BusinessRuleException>(() =>
            AppointmentRules.EnsureCanRecordOutcome(Scheduled(), AppointmentStatus.Cancelled, Start.AddHours(1)));
    }
}
