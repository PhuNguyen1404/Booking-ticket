using System.ComponentModel.DataAnnotations;

namespace CinemaBooking.Application.Common;

public sealed class BookingOptions
{
    public const string SectionName = "Booking";

    [Range(1, 60, ErrorMessage = "Booking:HoldMinutes must be between 1 and 60.")]
    public int HoldMinutes { get; set; } = 10;

    [Range(1, 20, ErrorMessage = "Booking:MaxSeatsPerBooking must be between 1 and 20.")]
    public int MaxSeatsPerBooking { get; set; } = 8;

    [Range(0, 1440, ErrorMessage = "Booking:CancelCutoffMinutes must be between 0 and 1440.")]
    public int CancelCutoffMinutes { get; set; } = 30;

    [Range(10, 3600, ErrorMessage = "Booking:ExpirySweepSeconds must be between 10 and 3600.")]
    public int ExpirySweepSeconds { get; set; } = 60;

    public bool ExpirySweepEnabled { get; set; } = true;

    [Range(1, 60, ErrorMessage = "Booking:PaymentTimeoutSeconds must be between 1 and 60.")]
    public int PaymentTimeoutSeconds { get; set; } = 10;
}
