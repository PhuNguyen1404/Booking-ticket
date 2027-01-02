namespace CinemaBooking.Application.Common;

public static class ErrorCodes
{
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string Forbidden = "FORBIDDEN";
    public const string NotFound = "NOT_FOUND";
    public const string EmailTaken = "EMAIL_TAKEN";
    public const string SeatUnavailable = "SEAT_UNAVAILABLE";
    public const string ShowtimeClosed = "SHOWTIME_CLOSED";
    public const string ShowtimeOverlap = "SHOWTIME_OVERLAP";
    public const string ResourceInUse = "RESOURCE_IN_USE";
    public const string BookingNotPending = "BOOKING_NOT_PENDING";
    public const string BookingExpired = "BOOKING_EXPIRED";
    public const string CancelWindowClosed = "CANCEL_WINDOW_CLOSED";
    public const string ComboUnavailable = "COMBO_UNAVAILABLE";
    public const string PaymentDeclined = "PAYMENT_DECLINED";
    public const string PaymentProviderError = "PAYMENT_PROVIDER_ERROR";
    public const string TooManyRequests = "TOO_MANY_REQUESTS";
    public const string InternalError = "INTERNAL_ERROR";
}
