using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Tests.TestSupport;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using static ClinicHub.Tests.TestSupport.TestData;

namespace ClinicHub.Tests.Appointments;

public sealed class CancelAppointmentTests : IDisposable
{
    private readonly TestData _data = new();
    private readonly FakeClinicClock _clock = new(At(Monday, 7));
    private readonly CancelAppointment.Handler _handler;

    public CancelAppointmentTests()
    {
        var options = Options.Create(new ClinicOptions { CancellationCutoffHours = 2 });
        _handler = new CancelAppointment.Handler(_data.Db, _clock, options, new AuditTrail(_data.Db, _clock, new HttpContextAccessor()), new Outbox(_data.Db, _clock, new HttpContextAccessor()), TestMetrics.Create());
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

    public void Dispose() => _data.Dispose();
}
