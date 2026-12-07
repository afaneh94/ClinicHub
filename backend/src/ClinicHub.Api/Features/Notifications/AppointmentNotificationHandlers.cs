using System.Globalization;
using ClinicHub.Api.Common.Messaging;
using ClinicHub.Api.Common.Notifications;
using ClinicHub.Api.Data;
using ClinicHub.Api.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Features.Notifications;

internal sealed record AppointmentInfo(int Id, int PatientId, string DoctorName, DateTime StartTime, Domain.AppointmentStatus Status)
{
    public string When => StartTime.ToString("ddd d MMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture);
}

internal static class AppointmentLookup
{
    public static Task<AppointmentInfo?> FindAsync(this ClinicHubDbContext db, int appointmentId, CancellationToken ct) =>
        db.Appointments.AsNoTracking()
            .Where(a => a.Id == appointmentId)
            .Select(a => new AppointmentInfo(a.Id, a.PatientId, a.Doctor.User.FullName, a.StartTime, a.Status))
            .FirstOrDefaultAsync(ct);
}

public sealed class AppointmentBookedHandler(ClinicHubDbContext db, INotificationSender sender)
    : OutboxMessageHandler<AppointmentBooked>
{
    protected override async Task HandleAsync(OutboxEnvelope envelope, AppointmentBooked domainEvent, CancellationToken ct)
    {
        var appointment = await db.FindAsync(domainEvent.AppointmentId, ct);
        if (appointment is null)
        {
            return;
        }

        await sender.SendAsync(envelope, appointment.PatientId, "booking_confirmation", "Appointment confirmed",
            $"Your appointment with {appointment.DoctorName} on {appointment.When} is confirmed.", ct);
    }
}

public sealed class AppointmentCancelledHandler(ClinicHubDbContext db, INotificationSender sender)
    : OutboxMessageHandler<AppointmentCancelled>
{
    protected override async Task HandleAsync(OutboxEnvelope envelope, AppointmentCancelled domainEvent, CancellationToken ct)
    {
        var appointment = await db.FindAsync(domainEvent.AppointmentId, ct);
        if (appointment is null)
        {
            return;
        }

        var message = domainEvent.CancelledByAdmin
            ? $"The clinic had to cancel your appointment with {appointment.DoctorName} on {appointment.When}. Please book a new time."
            : $"Your appointment with {appointment.DoctorName} on {appointment.When} has been cancelled.";
        await sender.SendAsync(envelope, appointment.PatientId, "cancellation", "Appointment cancelled", message, ct);
    }
}

public sealed class AppointmentReminderDueHandler(ClinicHubDbContext db, INotificationSender sender)
    : OutboxMessageHandler<AppointmentReminderDue>
{
    protected override async Task HandleAsync(OutboxEnvelope envelope, AppointmentReminderDue domainEvent, CancellationToken ct)
    {
        var appointment = await db.FindAsync(domainEvent.AppointmentId, ct);

        // Cancelled or rescheduled since the reminder was enqueued: nothing to remind about.
        if (appointment is not { Status: Domain.AppointmentStatus.Scheduled })
        {
            return;
        }

        await sender.SendAsync(envelope, appointment.PatientId, "reminder", "Appointment reminder",
            $"Reminder: you have an appointment with {appointment.DoctorName} on {appointment.When}.", ct);
    }
}

public sealed class AppointmentRescheduledHandler(ClinicHubDbContext db, INotificationSender sender)
    : OutboxMessageHandler<AppointmentRescheduled>
{
    protected override async Task HandleAsync(OutboxEnvelope envelope, AppointmentRescheduled domainEvent, CancellationToken ct)
    {
        var previous = await db.FindAsync(domainEvent.PreviousAppointmentId, ct);
        var current = await db.FindAsync(domainEvent.NewAppointmentId, ct);
        if (previous is null || current is null)
        {
            return;
        }

        await sender.SendAsync(envelope, current.PatientId, "reschedule", "Appointment rescheduled",
            $"Your appointment with {current.DoctorName} has moved from {previous.When} to {current.When}.", ct);
    }
}

public sealed class WaitlistSlotOpenedHandler(ClinicHubDbContext db, INotificationSender sender)
    : OutboxMessageHandler<WaitlistSlotOpened>
{
    protected override async Task HandleAsync(OutboxEnvelope envelope, WaitlistSlotOpened domainEvent, CancellationToken ct)
    {
        var entry = await db.WaitlistEntries.AsNoTracking()
            .Where(w => w.Id == domainEvent.WaitlistEntryId)
            .Select(w => new { w.PatientId, DoctorName = w.Doctor.User.FullName })
            .FirstOrDefaultAsync(ct);
        if (entry is null)
        {
            return;
        }

        var when = domainEvent.FreedSlotStart.ToString("ddd d MMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture);
        await sender.SendAsync(envelope, entry.PatientId, "waitlist", "A slot just opened up",
            $"A slot with {entry.DoctorName} on {when} has just become available. Book it soon - it is not reserved for you.", ct);
    }
}
