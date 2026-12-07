using ClinicHub.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Respawn;

namespace ClinicHub.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in memory against a real SQL Server database that exists only for this test run.
/// Server: TEST_SQL_CONNECTION (CI points it at a SQL Server service container), default LocalDB.
/// Background jobs are disabled; tests drive the outbox dispatcher and reminder scheduler explicitly.
/// </summary>
public sealed class ClinicHubApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string DefaultServer = @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=True";

    private Respawner? _respawner;

    public ClinicHubApiFactory()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("TEST_SQL_CONNECTION") ?? DefaultServer)
        {
            InitialCatalog = $"ClinicHub_IT_{Guid.NewGuid():N}"
        };
        ConnectionString = builder.ConnectionString;
        DatabaseName = builder.InitialCatalog;
    }

    public string ConnectionString { get; }
    public string DatabaseName { get; }
    public TestTimeProvider Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting (not ConfigureAppConfiguration) so values are visible to configuration read in Program.cs.
        builder.UseSetting("ConnectionStrings:ClinicHub", ConnectionString);
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdefghijklmnop");
        builder.UseSetting("Clinic:TimeZoneId", "UTC");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Database:SeedDemoData", "false");
        builder.UseSetting("Outbox:Enabled", "false");
        builder.UseSetting("Outbox:BatchSize", "3");
        builder.UseSetting("Reminders:Enabled", "false");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "10000");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    public async Task InitializeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ClinicHubDbContext>().Database.MigrateAsync();
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            TablesToIgnore = ["__EFMigrationsHistory"]
        });
    }

    /// <summary>Empties every table (keeping the schema) and rewinds the clock; called before each test.</summary>
    public async Task ResetAsync()
    {
        Clock.Reset();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();

        SqlConnection.ClearAllPools();
        var master = new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{DatabaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{DatabaseName}];
            END
            """;
        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ClinicHubApiFactory>
{
    public const string Name = "API against SQL Server";
}
