namespace CinemaBooking.Infrastructure.Persistence;

public enum DatabaseProvider
{
    SqlServer,
    Sqlite,
}

public sealed class DatabaseOptions
{
    public DatabaseProvider Provider { get; set; }

    public bool MigrateOnStartup { get; set; }
}
