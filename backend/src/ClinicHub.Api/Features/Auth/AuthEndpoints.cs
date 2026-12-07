using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Validation;

namespace ClinicHub.Api.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (Register.Request request, Register.Handler handler, CancellationToken ct) =>
                Results.Ok(await handler.HandleAsync(request, ct)))
            .WithValidation<Register.Request>()
            .Produces<AuthResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Register a new patient account")
            .AllowAnonymous();

        group.MapPost("/login", async (Login.Request request, Login.Handler handler, CancellationToken ct) =>
                Results.Ok(await handler.HandleAsync(request, ct)))
            .WithValidation<Login.Request>()
            .Produces<AuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithSummary("Log in and receive a JWT")
            .AllowAnonymous();

        group.MapGet("/me", (ClaimsPrincipal user, GetCurrentUser.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetUserId(), ct))
            .WithSummary("Get the signed-in user")
            .RequireAuthorization();

        return app;
    }
}
