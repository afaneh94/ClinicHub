using System.Security.Claims;
using ClinicHub.Api.Common.Auth;
using ClinicHub.Api.Common.Security;
using ClinicHub.Api.Common.Validation;

namespace ClinicHub.Api.Features.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/register", async (Register.Request request, Register.Handler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(request, ct)))
            .WithValidation<Register.Request>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(RateLimitingSetup.AuthPolicy)
            .WithName("Register")
            .WithSummary("Register a new patient account")
            .WithDescription("Creates a Patient account and signs it in. Doctor and admin accounts are created by an admin.")
            .AllowAnonymous();

        group.MapPost("/login", async (Login.Request request, Login.Handler handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.HandleAsync(request, ct)))
            .WithValidation<Login.Request>()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireRateLimiting(RateLimitingSetup.AuthPolicy)
            .WithName("Login")
            .WithSummary("Log in and receive an access token")
            .AllowAnonymous();

        group.MapGet("/me", (ClaimsPrincipal user, GetCurrentUser.Handler handler, CancellationToken ct) =>
                handler.HandleAsync(user.GetUserId(), ct))
            .Produces<UserDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .WithName("GetCurrentUser")
            .WithSummary("Get the signed-in user")
            .RequireAuthorization();

        return app;
    }
}
