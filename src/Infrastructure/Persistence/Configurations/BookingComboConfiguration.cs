using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaBooking.Infrastructure.Persistence.Configurations;

internal sealed class BookingComboConfiguration : IEntityTypeConfiguration<BookingCombo>
{
    public void Configure(EntityTypeBuilder<BookingCombo> builder)
    {
        builder.HasKey(x => new { x.BookingId, x.ComboId });
        builder.HasIndex(x => x.ComboId);

        builder.HasOne(x => x.Booking)
            .WithMany(b => b.Combos)
            .HasForeignKey(x => x.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Combo)
            .WithMany()
            .HasForeignKey(x => x.ComboId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
