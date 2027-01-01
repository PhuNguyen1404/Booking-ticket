using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaBooking.Infrastructure.Persistence.Configurations;

internal sealed class MovieConfiguration : IEntityTypeConfiguration<Movie>
{
    public void Configure(EntityTypeBuilder<Movie> builder)
    {
        builder.Property(m => m.Title).HasMaxLength(200);
        builder.Property(m => m.OriginalTitle).HasMaxLength(200);
        builder.Property(m => m.Director).HasMaxLength(200);
        builder.Property(m => m.ImdbRating).HasPrecision(3, 1);
        builder.Property(m => m.Genre).HasMaxLength(50);
        builder.Property(m => m.AgeRating).HasMaxLength(10);

        // Stored as one JSON column, so the lengths below describe the values rather than any column.
        builder.OwnsOne(m => m.Description, d =>
        {
            d.ToJson();
            d.Property(x => x.Tagline).HasMaxLength(200);
            d.Property(x => x.Synopsis).HasMaxLength(2000);
        });

        builder.HasMany(m => m.Cast)
            .WithOne(c => c.Movie)
            .HasForeignKey(c => c.MovieId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
