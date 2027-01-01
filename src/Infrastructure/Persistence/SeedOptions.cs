namespace CinemaBooking.Infrastructure.Persistence;

public sealed class SeedOptions
{
    public bool Enabled { get; set; }

    public string? AdminEmail { get; set; }

    public string? AdminPassword { get; set; }
}
