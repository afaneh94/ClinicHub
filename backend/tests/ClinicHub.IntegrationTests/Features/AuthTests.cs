using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicHub.Api.Domain;
using ClinicHub.Api.Features.Auth;
using ClinicHub.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.IntegrationTests.Features;

public sealed class AuthTests(ClinicHubApiFactory factory) : IntegrationTest(factory)
{
    private static async Task<AuthResponse> RegisterAsync(HttpClient client, string email = "new.patient@test.local")
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { email, password = "Str0ngPass!", fullName = "New Patient", phoneNumber = (string?)null });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<AuthResponse>(response);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });

    [Fact]
    public async Task Register_then_login_issue_tokens_that_identify_the_user()
    {
        var client = Anonymous();
        var registered = await RegisterAsync(client);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "NEW.patient@test.local", password = "Str0ngPass!" });
        var session = await ReadAsync<AuthResponse>(login);

        Assert.Equal(registered.User.Id, session.User.Id);
        Assert.Equal("Patient", session.User.Role);
        Assert.False(string.IsNullOrEmpty(session.RefreshToken));

        client.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken);
        var me = await ReadAsync<UserDto>(await client.GetAsync("/api/v1/auth/me"));
        Assert.Equal("new.patient@test.local", me.Email);
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem_details_with_trace_id()
    {
        await CreateUserAsync(UserRole.Patient, "someone@test.local");

        var response = await Anonymous().PostAsJsonAsync("/api/v1/auth/login", new { email = "someone@test.local", password = "Wrong-pass1" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(problem.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Duplicate_registration_is_a_conflict()
    {
        var client = Anonymous();
        await RegisterAsync(client);

        var again = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { email = "new.patient@test.local", password = "Str0ngPass!", fullName = "Again" });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Access_token_expires_according_to_the_injected_clock()
    {
        var patient = await CreateUserAsync(UserRole.Patient);
        var client = ClientFor(patient);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/auth/me")).StatusCode);

        Clock.Advance(TimeSpan.FromMinutes(16)); // access tokens live 15 minutes (+30 s skew)

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_reusing_an_old_one_revokes_the_whole_session()
    {
        var client = Anonymous();
        var first = await RegisterAsync(client);

        var rotated = await ReadAsync<AuthResponse>(await RefreshAsync(client, first.RefreshToken));
        Assert.NotEqual(first.RefreshToken, rotated.RefreshToken);

        // Replay of the already-rotated token = suspected theft.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, first.RefreshToken)).StatusCode);
        // ...which also kills the legitimate, newer token of the same family.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, rotated.RefreshToken)).StatusCode);

        var (reasons, audited) = await WithDbAsync(async db => (
            await db.RefreshTokens.Select(t => t.RevocationReason).ToListAsync(),
            await db.AuditLog.AnyAsync(a => a.Action == AuditActions.RefreshTokenReuseDetected)));
        Assert.Equal([RefreshTokenRevocation.ReuseDetected, RefreshTokenRevocation.Rotated], reasons.Order().ToList()!);
        Assert.True(audited);
    }

    [Fact]
    public async Task Concurrent_refreshes_with_the_same_token_let_at_most_one_succeed()
    {
        var client = Anonymous();
        var session = await RegisterAsync(client);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RefreshAsync(Factory.CreateClient(), session.RefreshToken)));

        Assert.True(responses.Count(r => r.StatusCode == HttpStatusCode.OK) <= 1);
        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Unauthorized }));
    }

    [Fact]
    public async Task Expired_refresh_token_is_rejected()
    {
        var client = Anonymous();
        var session = await RegisterAsync(client);

        Clock.Advance(TimeSpan.FromDays(8));

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, session.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        var client = Anonymous();
        var session = await RegisterAsync(client);

        var logout = await client.PostAsJsonAsync("/api/v1/auth/logout", new { refreshToken = session.RefreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, session.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Login_is_rate_limited_per_client()
    {
        using var limited = Factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitLimit", "3"));
        var client = limited.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nobody@test.local", password = "Whatever1" });
            statuses.Add(response.StatusCode);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                Assert.True(response.Headers.Contains("Retry-After"));
            }
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], statuses);
    }
}
