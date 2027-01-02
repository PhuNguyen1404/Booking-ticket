using CinemaBooking.Application.Common;

namespace CinemaBooking.Api.Errors;

public static class ErrorStatusMap
{
    public static int StatusFor(string code) => code switch
    {
        ErrorCodes.ValidationFailed => StatusCodes.Status400BadRequest,
        ErrorCodes.Unauthorized or ErrorCodes.InvalidCredentials => StatusCodes.Status401Unauthorized,
        ErrorCodes.PaymentDeclined => StatusCodes.Status402PaymentRequired,
        ErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
        ErrorCodes.NotFound => StatusCodes.Status404NotFound,
        ErrorCodes.EmailTaken
            or ErrorCodes.SeatUnavailable
            or ErrorCodes.ShowtimeClosed
            or ErrorCodes.ShowtimeOverlap
            or ErrorCodes.ResourceInUse
            or ErrorCodes.BookingNotPending
            or ErrorCodes.BookingExpired
            or ErrorCodes.CancelWindowClosed
            or ErrorCodes.ComboUnavailable => StatusCodes.Status409Conflict,
        ErrorCodes.TooManyRequests => StatusCodes.Status429TooManyRequests,
        ErrorCodes.PaymentProviderError => StatusCodes.Status502BadGateway,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static bool IsRetryable(string code) => code is ErrorCodes.SeatUnavailable
        or ErrorCodes.PaymentProviderError
        or ErrorCodes.TooManyRequests
        or ErrorCodes.InternalError;
}
