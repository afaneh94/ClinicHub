using System.Linq.Expressions;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Appointments;

public sealed record AppointmentDto(
    int Id,
    int DoctorId,
    string DoctorName,
    string SpecialtyName,
    int PatientId,
    string PatientName,
    DateTime StartTime,
    DateTime EndTime,
    AppointmentStatus Status,
    string? Reason,
    string? VisitNotes)
{
    /// <summary>Convenience flag for the UI; the server re-validates on cancel.</summary>
    public bool CanCancel { get; init; }

    internal static readonly Expression<Func<Appointment, AppointmentDto>> Projection = a => new AppointmentDto(
        a.Id,
        a.DoctorId,
        a.Doctor.User.FullName,
        a.Doctor.Specialty.Name,
        a.PatientId,
        a.Patient.FullName,
        a.StartTime,
        a.EndTime,
        a.Status,
        a.Reason,
        a.VisitNotes);
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
