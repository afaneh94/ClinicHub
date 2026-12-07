using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Http;
using ClinicHub.Api.Common.Time;
using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Appointments;

public static class AppointmentEndpoints
{
    public static IEndpointRouteBuilder MapAppointmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/appointments")
            .WithTags("Appointments")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        // Patient
        group.MapPost("/", async (BookAppointment.Request request, ClaimsPrincipal user, BookAppointment.Handler handler, CancellationToken ct) =>
            {
                var booked = await handler.HandleAsync(user.GetUserId(), request, ct);
                return TypedResults.Created($"/api/v1/appointments/{booked.Id}", booked);
            })
            .RequireAuthorization(p => p.RequireRole(Roles.Patient))
            .WithValidation<BookAppointment.Request>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("BookAppointment")
            .WithSummary("Book an appointment (patient)")
            .WithDescription("409 if the slot was taken (including by a concurrent request); 422 if the time is not a bookable slot.");

        group.MapGet("/mine", (AppointmentScope? scope, ClaimsPrincipal user, GetMyAppointments.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetUserId(), scope ?? AppointmentScope.Upcoming, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Patient))
            .Produces<IReadOnlyList<AppointmentDto>>()
            .WithName("GetMyAppointments")
            .WithSummary("My upcoming or past appointments (patient)");

        group.MapPost("/{id:int}/cancel", async (int id, ClaimsPrincipal user, CancelAppointment.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(id, user.GetUserId(), user.IsInRole(Roles.Admin), ct);
                return TypedResults.NoContent();
            })
            .RequireAuthorization(p => p.RequireRole(Roles.Patient, Roles.Admin))
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("CancelAppointment")
            .WithSummary("Cancel an appointment")
            .WithDescription("Patients: more than the configured cut-off (default 2 h) before start. Admins: any time before start.");

        group.MapPost("/{id:int}/reschedule", (int id, RescheduleAppointment.Request request, ClaimsPrincipal user, RescheduleAppointment.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, user.GetUserId(), request, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Patient))
            .WithValidation<RescheduleAppointment.Request>()
            .Produces<AppointmentDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("RescheduleAppointment")
            .WithSummary("Move my appointment to another free slot with the same doctor (patient)")
            .WithDescription("Atomic: books the new slot and cancels the old appointment in one transaction. " +
                             "Subject to the cancellation cut-off and the normal booking rules.");

        // Doctor
        group.MapGet("/agenda", (DateOnly? date, ClaimsPrincipal user, GetDoctorAgenda.Handler handler, IClinicClock clock, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), date ?? clock.Today, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Doctor))
            .Produces<GetDoctorAgenda.Response>()
            .WithName("GetDoctorAgenda")
            .WithSummary("My agenda for a day (doctor)");

        group.MapPatch("/{id:int}/outcome", (int id, RecordOutcome.Request request, ClaimsPrincipal user, RecordOutcome.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, user.GetDoctorId(), request, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Doctor))
            .WithValidation<RecordOutcome.Request>()
            .Produces<AppointmentDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithName("RecordOutcome")
            .WithSummary("Mark Completed / NoShow and add visit notes (doctor)");

        // Admin
        group.MapGet("/", ([AsParameters] ListAppointments.Query query, ListAppointments.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(query, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Admin))
            .Produces<PagedResult<AppointmentDto>>()
            .WithName("ListAppointments")
            .WithSummary("All appointments with filters and paging (admin)");

        return app;
    }
}
