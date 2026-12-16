using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Common;

public static class DbUpdateExceptionExtensions
{
    /// <summary>True when SQL Server rejected the write because of a unique index or constraint (2601, 2627).</summary>
    public static bool IsUniqueViolation(this DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}
