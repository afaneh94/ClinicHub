using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ClinicHub.Api.Data;

public static class DbUpdateExceptionExtensions
{
    // 2601: duplicate key row in object with unique index; 2627: unique/primary key constraint violation.
    private static readonly int[] UniqueViolationNumbers = [2601, 2627];

    public static bool IsUniqueConstraintViolation(this DbUpdateException exception) =>
        exception.InnerException is SqlException sql && UniqueViolationNumbers.Contains(sql.Number);

    public static bool IsUniqueConstraintViolation(this DbUpdateException exception, string indexName) =>
        exception.IsUniqueConstraintViolation() &&
        exception.InnerException!.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
