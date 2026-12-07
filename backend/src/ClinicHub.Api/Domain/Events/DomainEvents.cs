namespace ClinicHub.Api.Domain.Events;

/// <summary>
/// Something that happened in the domain and must be acted upon reliably (notifications, reminders).
/// Events are written to the outbox in the same transaction as the change and carry ids only:
/// handlers load current data, so no personal data sits in the outbox table.
/// </summary>
public interface IDomainEvent;

public sealed record AppointmentBooked(int AppointmentId) : IDomainEvent;

public sealed record AppointmentCancelled(int AppointmentId, bool CancelledByAdmin) : IDomainEvent;


public sealed record AppointmentReminderDue(int AppointmentId) : IDomainEvent;

public sealed record AppointmentRescheduled(int PreviousAppointmentId, int NewAppointmentId) : IDomainEvent;

public sealed record WaitlistSlotOpened(int WaitlistEntryId, DateTime FreedSlotStart) : IDomainEvent;
