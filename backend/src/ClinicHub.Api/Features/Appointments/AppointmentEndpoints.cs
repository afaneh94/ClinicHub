using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Validation;
using ClinicHub.Api.Domain;

namespace ClinicHub.Api.Features.Appointments;

public static class AppointmentEndpoints
{
    public static IEndpointRouteBuilder MapAppointmentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/appointments").WithTags("Appointments").RequireAuthorization();

        // Patient
        group.MapPost("/", async (BookAppointment.Request request, ClaimsPrincipal user, BookAppointment.Handler handler, CancellationToken ct) =>
            {
                var booked = await handler.HandleAsync(user.GetUserId(), request, ct);
                return Results.Created($"/api/appointments/{booked.Id}", booked);
            })
            .RequireAuthorization(p => p.RequireRole(Roles.Patient))
            .WithValidation<BookAppointment.Request>()
            .Produces<AppointmentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithSummary("Book an appointment (patient)");

        group.MapGet("/mine", (AppointmentScope? scope, ClaimsPrincipal user, GetMyAppointments.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetUserId(), scope ?? AppointmentScope.Upcoming, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Patient))
            .WithSummary("My upcoming or past appointments (patient)");

        group.MapPost("/{id:int}/cancel", async (int id, ClaimsPrincipal user, CancelAppointment.Handler handler, CancellationToken ct) =>
            {
                await handler.HandleAsync(id, user.GetUserId(), user.IsInRole(Roles.Admin), ct);
                return Results.NoContent();
            })
            .RequireAuthorization(p => p.RequireRole(Roles.Patient, Roles.Admin))
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .WithSummary("Cancel an appointment (patient: > 2h before start; admin: any time before start)");

        // Doctor
        group.MapGet("/agenda", (DateOnly? date, ClaimsPrincipal user, GetDoctorAgenda.Handler handler, Common.Time.IClinicClock clock, CancellationToken ct) =>
                handler.HandleAsync(user.GetDoctorId(), date ?? clock.Today, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Doctor))
            .WithSummary("My agenda for a day (doctor)");

        group.MapPatch("/{id:int}/outcome", (int id, RecordOutcome.Request request, ClaimsPrincipal user, RecordOutcome.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(id, user.GetDoctorId(), request, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Doctor))
            .WithValidation<RecordOutcome.Request>()
            .WithSummary("Mark Completed / NoShow and add visit notes (doctor)");

        // Admin
        group.MapGet("/", ([AsParameters] ListAppointments.Query query, ListAppointments.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(query, ct))
            .RequireAuthorization(p => p.RequireRole(Roles.Admin))
            .WithSummary("All appointments with filters and paging (admin)");

        return app;
    }
}
