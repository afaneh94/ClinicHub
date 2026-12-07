using System.Net;
using System.Text.Json;
using ClinicHub.IntegrationTests.Infrastructure;

namespace ClinicHub.IntegrationTests.Features;

/// <summary>Cross-cutting HTTP behaviour: health, correlation ids, security headers, versioning, problem details.</summary>
public sealed class PlatformTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_report_healthy(string url)
    {
        var response = await Anonymous().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Readiness_includes_the_database_check_but_liveness_does_not()
    {
        using var ready = JsonDocument.Parse(await Anonymous().GetStringAsync("/health/ready"));
        using var live = JsonDocument.Parse(await Anonymous().GetStringAsync("/health/live"));

        Assert.Equal("database", ready.RootElement.GetProperty("checks")[0].GetProperty("name").GetString());
        Assert.Equal(0, live.RootElement.GetProperty("checks").GetArrayLength());
    }

    [Fact]
    public async Task A_valid_correlation_id_is_echoed_and_an_invalid_one_is_replaced()
    {
        var client = Anonymous();
        using var valid = new HttpRequestMessage(HttpMethod.Get, "/api/v1/specialties");
        valid.Headers.Add("X-Correlation-ID", "checkout-42");
        using var invalid = new HttpRequestMessage(HttpMethod.Get, "/api/v1/specialties");
        invalid.Headers.Add("X-Correlation-ID", "<script>");

        var echoed = (await client.SendAsync(valid)).Headers.GetValues("X-Correlation-ID").Single();
        var replaced = (await client.SendAsync(invalid)).Headers.GetValues("X-Correlation-ID").Single();

        Assert.Equal("checkout-42", echoed);
        Assert.Matches("^[0-9a-f]{32}$", replaced);
    }

    [Fact]
    public async Task Api_responses_carry_security_headers_and_are_not_cacheable()
    {
        var response = await Anonymous().GetAsync("/api/v1/specialties");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("1.0", response.Headers.GetValues("api-supported-versions").Single());
    }

    [Fact]
    public async Task Unsupported_api_version_is_rejected()
    {
        var response = await Anonymous().GetAsync("/api/v2/specialties");

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Not_found_resources_return_problem_details_with_instance_and_trace_id()
    {
        var response = await Anonymous().GetAsync("/api/v1/doctors/987654");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("GET /api/v1/doctors/987654", problem.RootElement.GetProperty("instance").GetString());
        Assert.True(problem.RootElement.TryGetProperty("traceId", out _));
    }
}
