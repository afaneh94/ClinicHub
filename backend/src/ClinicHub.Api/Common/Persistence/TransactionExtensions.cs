using ClinicHub.Api.Common.Errors;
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
    /// <remarks>
    /// The operation is deliberately not replayed after a transient failure: after the first SaveChanges the
    /// change tracker already reflects the rolled-back attempt, so a blind replay could insert half a use case.
    /// Instead the caller gets a 503 and can safely retry the whole request (the transaction was rolled back).
    /// </remarks>
    public static Task<T> InTransactionAsync<T>(this ClinicHubDbContext db, Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        var attempted = false;
        var strategy = db.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(async cancellationToken =>
        {
            if (attempted)
            {
                throw new ServiceUnavailableException("A temporary database problem interrupted the operation. Nothing was saved; please try again.");
            }
            attempted = true;

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var result = await operation(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }, ct);
    }
}
