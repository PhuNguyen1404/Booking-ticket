using CinemaBooking.Application.Abstractions;

using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace CinemaBooking.Infrastructure.Persistence;

public sealed class DbErrorClassifier : IDbErrorClassifier
{
    private const int SqlServerDuplicateKeyRow = 2601;
    private const int SqlServerUniqueConstraint = 2627;
    private const int SqliteConstraint = 19;
    private const int SqliteConstraintPrimaryKey = 1555;
    private const int SqliteConstraintUnique = 2067;

    public bool IsUniqueViolation(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: SqlServerDuplicateKeyRow or SqlServerUniqueConstraint }
                or SqliteException
                {
                    SqliteErrorCode: SqliteConstraint,
                    SqliteExtendedErrorCode: SqliteConstraintUnique or SqliteConstraintPrimaryKey,
                })
            {
                return true;
            }
        }

        return false;
    }
}
