namespace CinemaBooking.Application.Abstractions;

public interface IDbErrorClassifier
{
    /// <summary>Whether the exception, or one it wraps, is a unique index or primary key violation.</summary>
    bool IsUniqueViolation(Exception ex);

    /// <summary>Whether the exception, or one it wraps, is a foreign key violation.</summary>
    bool IsForeignKeyViolation(Exception ex);
}
