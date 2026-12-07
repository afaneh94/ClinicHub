using Asp.Versioning;

namespace ClinicHub.Api.Common.Http;

public static class ApiRoutes
{
    /// <summary>Current (and only) public API version. Routes are /api/v1/...</summary>
    public static readonly ApiVersion V1 = new(1, 0);

    public const string V1Prefix = "/api/v1";

    /// <summary>
    /// Maps a versioned "/api/v{version}" group that all feature slices hang their routes off.
    /// Adding v2 later means declaring it here and mapping changed endpoints with <c>MapToApiVersion</c>.
    /// </summary>
    public static RouteGroupBuilder MapVersionedApi(this IEndpointRouteBuilder app) =>
        app.NewVersionedApi("ClinicHub")
            .MapGroup("/api/v{version:apiVersion}")
            .HasApiVersion(V1)
            .ProducesProblem(StatusCodes.Status500InternalServerError);
}
