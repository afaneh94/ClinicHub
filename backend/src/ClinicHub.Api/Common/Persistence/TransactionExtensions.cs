using ClinicHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Common.Persistence;

public static class TransactionExtensions
{
    /// <summary>
    /// Runs <paramref name="operation"/> in a database transaction under the configured execution strategy
    /// (SQL Server retry-on-failure requires user transactions to be wrapped this way). Used when one use case
    /// needs several SaveChanges calls to be atomic, e.g. inserting an appointment and then writing the audit
    /// entry and outbox message that reference its generated id.
    /// </summary>
    public static Task<T> InTransactionAsync<T>(this ClinicHubDbContext db, Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async cancellationToken =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var result = await operation(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }, ct);
    }
}
