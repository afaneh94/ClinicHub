using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace ClinicHub.Api.Data;

/// <summary>Creates raw ADO.NET connections for Dapper-based read models (dashboard/reports).</summary>
public interface IDbConnectionFactory
{
    Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}

public sealed class SqlConnectionFactory(IConfiguration configuration) : IDbConnectionFactory
{
    private readonly string _connectionString = configuration.GetConnectionString("ClinicHub")
        ?? throw new InvalidOperationException("Connection string 'ClinicHub' is not configured.");

    public async Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
