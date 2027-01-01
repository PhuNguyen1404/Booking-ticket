namespace CinemaBooking.Application.Common;

/// <summary>An expected failure. <see cref="Code"/> is one of <see cref="ErrorCodes"/> and the message is shown to clients.</summary>
public sealed class AppException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public IReadOnlyDictionary<string, object?>? Extensions { get; init; }
}
