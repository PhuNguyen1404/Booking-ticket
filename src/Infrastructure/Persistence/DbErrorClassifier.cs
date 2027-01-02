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
    private const int SqlServerConstraintConflict = 547;
    private const int SqliteConstraintForeignKey = 787;
    private const int SqliteConstraintTrigger = 1811;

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

    public bool IsForeignKeyViolation(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is SqlException { Number: SqlServerConstraintConflict }
                or SqliteException
                {
                    SqliteErrorCode: SqliteConstraint,
                    SqliteExtendedErrorCode: SqliteConstraintForeignKey,
                }
                || IsSqliteRestrictViolation(current))
            {
                return true;
            }
        }

        return false;
    }

    // SQLite enforces ON DELETE RESTRICT as an internal trigger, so a blocked delete carries the trigger code.
    // The message tells it apart from a trigger that raises for another reason.
    private static bool IsSqliteRestrictViolation(Exception ex) =>
        ex is SqliteException { SqliteErrorCode: SqliteConstraint, SqliteExtendedErrorCode: SqliteConstraintTrigger }
        && ex.Message.Contains("FOREIGN KEY constraint failed", StringComparison.Ordinal);
}
