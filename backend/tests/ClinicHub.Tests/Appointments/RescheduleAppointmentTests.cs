using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Tests.TestSupport;
using static ClinicHub.Tests.TestSupport.TestData;

namespace ClinicHub.Tests.Appointments;

public sealed class RescheduleAppointmentTests : IDisposable
{
    private readonly TestData _data = new();
    private readonly FakeClinicClock _clock = new(At(Monday, 6));
    private readonly RescheduleAppointment.Handler _handler;

    public RescheduleAppointmentTests() => _handler = HandlerFactory.Reschedule(_data, _clock);

    private Task<AppointmentDto> Reschedule(Appointment appointment, DateTime newStart, int? patientId = null) =>
        _handler.HandleAsync(appointment.Id, patientId ?? appointment.PatientId, new RescheduleAppointment.Request(newStart), CancellationToken.None);

    [Fact]
    public async Task Moves_the_appointment_by_cancelling_the_old_and_booking_the_new_slot()
    {
        var original = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 10));

        var moved = await Reschedule(original, At(Monday, 11));

        Assert.Equal(At(Monday, 11), moved.StartTime);
        Assert.Equal(AppointmentStatus.Scheduled, moved.Status);
        Assert.Equal(AppointmentStatus.Cancelled, _data.Db.Appointments.Single(a => a.Id == original.Id).Status);
        Assert.Equal(original.Id, _data.Db.Appointments.Single(a => a.Id == moved.Id).RescheduledFromAppointmentId);
        Assert.Contains(_data.Db.OutboxMessages, m => m.Type == nameof(Api.Domain.Events.AppointmentRescheduled));
    }

    [Fact]
    public async Task Moving_within_the_cancellation_cutoff_is_rejected()
    {
        _clock.Now = At(Monday, 8, 30);
        var original = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 10));

        await Assert.ThrowsAsync<BusinessRuleException>(() => Reschedule(original, At(Monday, 11)));
        Assert.Equal(AppointmentStatus.Scheduled, _data.Db.Appointments.Single(a => a.Id == original.Id).Status);
    }

    [Fact]
    public async Task Moving_to_a_taken_slot_is_a_conflict_and_keeps_the_original()
    {
        var original = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 10));
        _data.AddAppointment(_data.Doctor, _data.OtherPatient, At(Monday, 11));

        await Assert.ThrowsAsync<ConflictException>(() => Reschedule(original, At(Monday, 11)));
        Assert.Equal(AppointmentStatus.Scheduled, _data.Db.Appointments.Single(a => a.Id == original.Id).Status);
    }

    [Fact]
    public async Task Moving_to_the_directly_following_slot_is_allowed()
    {
        var original = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 10));

        var moved = await Reschedule(original, At(Monday, 10, 30));

        Assert.Equal(At(Monday, 10, 30), moved.StartTime);
    }

    [Fact]
    public async Task Another_patients_appointment_cannot_be_moved()
    {
        var original = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 10));

        await Assert.ThrowsAsync<NotFoundException>(() => Reschedule(original, At(Monday, 11), _data.OtherPatient.Id));
    }

    public void Dispose() => _data.Dispose();
}
