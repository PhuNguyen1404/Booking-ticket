namespace CinemaBooking.Application.Abstractions;

public interface IDbErrorClassifier
{
    /// <summary>Whether the exception, or one it wraps, is a unique index or primary key violation.</summary>
    bool IsUniqueViolation(Exception ex);
}
