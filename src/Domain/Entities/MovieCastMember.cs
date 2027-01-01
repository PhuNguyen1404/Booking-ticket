namespace CinemaBooking.Domain.Entities;

public sealed class MovieCastMember
{
    public int Id { get; set; }

    public int MovieId { get; set; }

    public Movie Movie { get; set; } = null!;

    public required string ActorName { get; set; }

    public required string CharacterName { get; set; }

    public required string CharacterDescription { get; set; }

    public int BillingOrder { get; set; }
}
