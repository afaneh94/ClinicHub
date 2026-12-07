# ADR 0005 – Transactional outbox for notifications, reminders and waitlist offers

**Status:** Accepted

## Context

Booking, cancelling and rescheduling should notify patients; appointments need a reminder 24 hours ahead; a freed
slot should be offered to the next patient on the waitlist. Sending these inline would either make the request
fail when the notification channel fails, or lose the notification when the process dies after commit
("dual write" problem). There is no message broker in this deployment.

## Decision

- Use cases stage domain events (`AppointmentBooked`, `AppointmentCancelled`, `AppointmentRescheduled`,
  `WaitlistSlotOpened`, `AppointmentReminderDue`) with `IOutbox.Enqueue`. They are written to `OutboxMessages` by
  the same `SaveChanges`/transaction as the business change, together with the request's correlation id.
- `OutboxProcessor` (a `BackgroundService`) calls `OutboxDispatcher` every `Outbox:PollIntervalSeconds`.
  The dispatcher **claims** a batch with one statement:
  `UPDATE TOP-n ... WITH (UPDLOCK, READPAST, ROWLOCK) SET LockedUntilUtc = lease, Attempts += 1 OUTPUT ...`.
  Concurrent instances skip each other's rows instead of blocking; a crashed instance's lease expires.
- Each message is handled in its own DI scope. Failures are retried with exponential backoff (capped at one hour)
  and **parked** after `Outbox:MaxAttempts`, with `LastError` kept for inspection. Metrics:
  `clinichub.outbox.processed`, `clinichub.outbox.failed{parked}`.
- Delivery is at-least-once, so handlers are idempotent: notifications have a unique
  `(SourceMessageId, UserId)` and duplicates are ignored.
- `ReminderJob` periodically enqueues `AppointmentReminderDue` for appointments starting within
  `Reminders:LeadHours`, with deduplication key `appointment-reminder:{id}` backed by a filtered unique index, so
  overlapping runs or several instances cannot remind twice.
- Notifications are *simulated*: `SimulatedNotificationSender` stores an in-app notification (shown in the
  toolbar bell) and logs ids only, never message content. A real email/SMS sender would implement the same
  interface.
- Multi-`SaveChanges` use cases run through `InTransactionAsync`, which refuses to blindly replay the operation
  after a transient failure under the retrying execution strategy (the change tracker would already hold the
  first attempt's state) and returns 503 instead, so the client can retry the whole request.

## Consequences

- No lost or phantom notifications: they exist if and only if the business change committed.
- Notifications are eventually consistent (seconds). The UI polls the bell once a minute.
- The database doubles as the queue. That is fine at clinic scale; the claim query and filtered pending index
  keep polling cheap. A high-volume system would relay the outbox to a broker instead of handling in-process.
- Integration tests disable the hosted services and drive `OutboxDispatcher` / `ReminderScheduler` directly with
  a fake clock: retry with backoff, parking, two concurrent dispatchers processing every message exactly once,
  and reminder deduplication.

## Alternatives considered

- **Send inline after commit** – simplest, loses messages on crashes and couples request latency to the channel.
- **Hangfire / Quartz** – good schedulers, but an extra dependency and schema for what is one polling loop.
- **A message broker (Service Bus, RabbitMQ)** – the right next step at scale, still requires an outbox for
  atomicity with the database write.
