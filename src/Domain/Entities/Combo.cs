namespace CinemaBooking.Domain.Entities;

public sealed class Combo
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public long PriceVnd { get; set; }

    public string? ImageUrl { get; set; }

    /// <summary>A hidden combo is not offered to customers.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
