using ClinicHub.Api.Common.Auditing;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Scheduling;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Features.Appointments;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace ClinicHub.Tests.TestSupport;

/// <summary>Wires appointment handlers by hand over the in-memory database (no DI container in unit tests).</summary>
public static class HandlerFactory
{
    public static readonly IOptions<ClinicOptions> ClinicOptions = Options.Create(new ClinicOptions { CancellationCutoffHours = 2 });

    public static BookAppointment.Handler Book(TestData data, IClinicClock clock) =>
        new(data.Db, SlotBooking(data, clock), clock, Audit(data, clock), Outbox(data, clock), TestMetrics.Create());

    public static CancelAppointment.Handler Cancel(TestData data, IClinicClock clock) =>
        new(data.Db, clock, ClinicOptions, Audit(data, clock), Outbox(data, clock), Waitlist(data, clock), TestMetrics.Create());

    public static RescheduleAppointment.Handler Reschedule(TestData data, IClinicClock clock) =>
        new(data.Db, SlotBooking(data, clock), clock, ClinicOptions, Audit(data, clock), Outbox(data, clock), Waitlist(data, clock), TestMetrics.Create());

    private static SlotBooking SlotBooking(TestData data, IClinicClock clock) =>
        new(data.Db, new SlotAvailabilityService(data.Db, clock), clock, TestMetrics.Create());

    private static AuditTrail Audit(TestData data, IClinicClock clock) => new(data.Db, clock, new HttpContextAccessor());

    private static WaitlistPromotion Waitlist(TestData data, IClinicClock clock) => new(data.Db, Outbox(data, clock), clock);

    private static Outbox Outbox(TestData data, IClinicClock clock) => new(data.Db, clock, new HttpContextAccessor());
}
