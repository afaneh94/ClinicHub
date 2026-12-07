using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Tests.TestSupport;
using static ClinicHub.Tests.TestSupport.TestData;

namespace ClinicHub.Tests.Appointments;

public sealed class CancelAppointmentTests : IDisposable
{
    private readonly TestData _data = new();
    private readonly FakeClinicClock _clock = new(At(Monday, 7));
    private readonly CancelAppointment.Handler _handler;

    public CancelAppointmentTests()
    {
        _handler = HandlerFactory.Cancel(_data, _clock);
    }

    [Fact]
    public async Task Patient_cancels_own_appointment_more_than_two_hours_ahead()
    {
        var appointment = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 11));

        await _handler.HandleAsync(appointment.Id, _data.Patient.Id, isAdmin: false, CancellationToken.None);

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
        Assert.NotNull(appointment.CancelledAtUtc);
    }

    [Fact]
    public async Task Patient_cannot_cancel_within_two_hours_of_start()
    {
        var appointment = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 9));
        _clock.Now = At(Monday, 7, 30);

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _handler.HandleAsync(appointment.Id, _data.Patient.Id, isAdmin: false, CancellationToken.None));

        Assert.Equal(AppointmentStatus.Scheduled, appointment.Status);
    }

    [Fact]
    public async Task Patient_cannot_cancel_someone_elses_appointment()
    {
        var appointment = _data.AddAppointment(_data.Doctor, _data.OtherPatient, At(Monday, 11));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _handler.HandleAsync(appointment.Id, _data.Patient.Id, isAdmin: false, CancellationToken.None));
    }

    [Fact]
    public async Task Admin_can_cancel_inside_the_patient_cutoff()
    {
        var appointment = _data.AddAppointment(_data.Doctor, _data.OtherPatient, At(Monday, 9));
        _clock.Now = At(Monday, 8, 30);

        await _handler.HandleAsync(appointment.Id, userId: 1, isAdmin: true, CancellationToken.None);

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
    }

    [Fact]
    public async Task Cancelling_notifies_the_longest_waiting_patient_for_that_doctor_and_day()
    {
        var appointment = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 11));
        var third = _data.AddUser("third@test.local", "Patient C");
        var first = AddWaitlistEntry(_data.OtherPatient, createdAt: new DateTime(2026, 12, 1, 8, 0, 0));
        var second = AddWaitlistEntry(third, createdAt: new DateTime(2026, 12, 2, 8, 0, 0));

        await _handler.HandleAsync(appointment.Id, _data.Patient.Id, isAdmin: false, CancellationToken.None);

        Assert.Equal(WaitlistStatus.Notified, first.Status);
        Assert.Equal(WaitlistStatus.Waiting, second.Status);
        Assert.Contains(_data.Db.OutboxMessages, m => m.Type == nameof(Api.Domain.Events.WaitlistSlotOpened));
    }

    [Fact]
    public async Task Cancelling_without_anyone_waiting_enqueues_only_the_cancellation()
    {
        var appointment = _data.AddAppointment(_data.Doctor, _data.Patient, At(Monday, 11));

        await _handler.HandleAsync(appointment.Id, _data.Patient.Id, isAdmin: false, CancellationToken.None);

        var message = Assert.Single(_data.Db.OutboxMessages);
        Assert.Equal(nameof(Api.Domain.Events.AppointmentCancelled), message.Type);
    }

    private WaitlistEntry AddWaitlistEntry(User patient, DateTime createdAt)
    {
        var entry = new WaitlistEntry { DoctorId = _data.Doctor.Id, PatientId = patient.Id, Date = Monday, CreatedAtUtc = createdAt };
        _data.Db.WaitlistEntries.Add(entry);
        _data.Db.SaveChanges();
        return entry;
    }

    public void Dispose() => _data.Dispose();
}
