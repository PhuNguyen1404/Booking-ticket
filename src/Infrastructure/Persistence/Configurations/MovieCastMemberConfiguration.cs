using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaBooking.Infrastructure.Persistence.Configurations;

internal sealed class MovieCastMemberConfiguration : IEntityTypeConfiguration<MovieCastMember>
{
    public void Configure(EntityTypeBuilder<MovieCastMember> builder)
    {
        builder.Property(c => c.ActorName).HasMaxLength(100);
        builder.Property(c => c.CharacterName).HasMaxLength(150);
        builder.Property(c => c.CharacterDescription).HasMaxLength(500);
        builder.HasIndex(c => new { c.MovieId, c.BillingOrder }).IsUnique();
    }
}
