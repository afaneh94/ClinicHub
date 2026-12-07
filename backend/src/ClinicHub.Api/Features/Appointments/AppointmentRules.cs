using ClinicHub.Api.Common.Errors;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Appointments;

/// <summary>Pure business rules for the appointment lifecycle (no I/O, clock passed in).</summary>
public static class AppointmentRules
{
    public static bool CanPatientCancel(Appointment appointment, DateTime now, int cutoffHours) =>
        appointment.Status == AppointmentStatus.Scheduled &&
        appointment.StartTime - now > TimeSpan.FromHours(cutoffHours);

    public static void EnsureCanCancel(Appointment appointment, DateTime now, int cutoffHours, bool isAdmin)
    {
        if (appointment.Status != AppointmentStatus.Scheduled)
        {
            throw new BusinessRuleException($"Only scheduled appointments can be cancelled (current status: {appointment.Status}).");
        }

        if (appointment.StartTime <= now)
        {
            throw new BusinessRuleException("Appointments that have already started cannot be cancelled.");
        }

        // Admins (front desk) may cancel late, e.g. when a doctor falls ill; patients must respect the cut-off.
        if (!isAdmin && !CanPatientCancel(appointment, now, cutoffHours))
        {
            throw new BusinessRuleException($"Appointments can only be cancelled more than {cutoffHours} hours before the start time.");
        }
    }

    public static void EnsureCanRecordOutcome(Appointment appointment, AppointmentStatus outcome, DateTime now)
    {
        if (outcome is not (AppointmentStatus.Completed or AppointmentStatus.NoShow))
        {
            throw new BusinessRuleException("Outcome must be Completed or NoShow.");
        }

        if (appointment.Status == AppointmentStatus.Cancelled)
        {
            throw new BusinessRuleException("A cancelled appointment cannot be marked as completed or no-show.");
        }

        if (appointment.StartTime > now)
        {
            throw new BusinessRuleException("An outcome can only be recorded once the appointment has started.");
        }
    }
}
