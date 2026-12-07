using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Appointments;
using ClinicHub.Tests.TestSupport;
using Microsoft.AspNetCore.Http;
using static ClinicHub.Tests.TestSupport.TestData;

namespace ClinicHub.Tests.Appointments;

public sealed class BookAppointmentTests : IDisposable
{
    private readonly TestData _data = new();
    private readonly FakeClinicClock _clock = new(At(Monday, 8));
    private readonly BookAppointment.Handler _handler;

    public BookAppointmentTests()
    {
        _handler = new BookAppointment.Handler(_data.Db, new SlotAvailabilityService(_data.Db, _clock), _clock, new AuditTrail(_data.Db, _clock, new HttpContextAccessor()), new Outbox(_data.Db, _clock, new HttpContextAccessor()), TestMetrics.Create());
    }

    private Task<AppointmentDto> Book(int patientId, DateTime start, Doctor? doctor = null) =>
        _handler.HandleAsync(patientId, new BookAppointment.Request((doctor ?? _data.Doctor).Id, start, "Check-up"), CancellationToken.None);

    [Fact]
    public async Task Books_a_free_slot_and_derives_end_time_from_slot_length()
    {
        var result = await Book(_data.Patient.Id, At(Monday, 9, 30));

        Assert.Equal(AppointmentStatus.Scheduled, result.Status);
        Assert.Equal(At(Monday, 10), result.EndTime);
        Assert.Equal("Dr. Test A", result.DoctorName);
        Assert.Single(_data.Db.Appointments);
    }

    [Fact]
    public async Task Booking_writes_an_audit_entry_and_an_outbox_event_for_the_new_appointment()
    {
        var result = await Book(_data.Patient.Id, At(Monday, 11));

        var entry = Assert.Single(_data.Db.AuditLog);
        Assert.Equal(AuditActions.AppointmentBooked, entry.Action);
        Assert.Equal(result.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), entry.EntityId);

        var message = Assert.Single(_data.Db.OutboxMessages);
        Assert.Equal(nameof(Api.Domain.Events.AppointmentBooked), message.Type);
        Assert.Contains($"\"appointmentId\":{result.Id}", message.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Booking_an_already_booked_slot_is_a_conflict()
    {
        await Book(_data.Patient.Id, At(Monday, 9));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => Book(_data.OtherPatient.Id, At(Monday, 9)));

        Assert.Contains("already been booked", ex.Message);
        Assert.Single(_data.Db.Appointments);
    }

    [Fact]
    public async Task A_cancelled_appointment_frees_the_slot()
    {
        _data.AddAppointment(_data.Doctor, _data.OtherPatient, At(Monday, 10), status: AppointmentStatus.Cancelled);

        var result = await Book(_data.Patient.Id, At(Monday, 10));

        Assert.Equal(AppointmentStatus.Scheduled, result.Status);
    }

    [Theory]
    [InlineData(9, 15)]  // not aligned to the 30-minute grid
    [InlineData(13, 0)]  // outside the working window
    public async Task Rejects_times_that_are_not_available_slots(int hour, int minute)
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Book(_data.Patient.Id, At(Monday, hour, minute)));
    }

    [Fact]
    public async Task Rejects_booking_in_the_past()
    {
        _clock.Now = At(Monday, 10, 5);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => Book(_data.Patient.Id, At(Monday, 10)));

        Assert.Contains("past", ex.Message);
    }

    [Fact]
    public async Task Rejects_booking_on_a_blocked_date()
    {
        _data.Db.DoctorTimeOff.Add(new DoctorTimeOff { DoctorId = _data.Doctor.Id, StartDate = Monday, EndDate = Monday });
        await _data.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => Book(_data.Patient.Id, At(Monday, 9)));
    }

    [Fact]
    public async Task Patient_cannot_hold_two_overlapping_appointments_with_different_doctors()
    {
        await Book(_data.Patient.Id, At(Monday, 11));

        await Assert.ThrowsAsync<ConflictException>(() => Book(_data.Patient.Id, At(Monday, 11), _data.OtherDoctor));
    }

    [Fact]
    public async Task Unknown_doctor_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _handler.HandleAsync(_data.Patient.Id, new BookAppointment.Request(999, At(Monday, 9), null), CancellationToken.None));
    }

    public void Dispose() => _data.Dispose();
}
