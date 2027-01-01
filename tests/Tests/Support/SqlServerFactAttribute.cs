namespace CinemaBooking.Tests.Support;

/// <summary>A fact that needs a real SQL Server; skipped when none is configured.</summary>
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string ConnectionStringVariable = "CINEMABOOKING_TEST_SQLSERVER";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionStringVariable)))
        {
            Skip = $"Set {ConnectionStringVariable} to a SQL Server connection string to run.";
        }
    }
}
