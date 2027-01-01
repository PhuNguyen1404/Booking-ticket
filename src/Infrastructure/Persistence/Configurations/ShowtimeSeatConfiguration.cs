using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaBooking.Infrastructure.Persistence.Configurations;

internal sealed class ShowtimeSeatConfiguration : IEntityTypeConfiguration<ShowtimeSeat>
{
    public void Configure(EntityTypeBuilder<ShowtimeSeat> builder)
    {
        builder.HasKey(s => new { s.ShowtimeId, s.SeatId });

        builder.HasIndex(s => s.BookingId);
        builder.HasIndex(s => new { s.Status, s.HeldUntil });

        builder.HasOne(s => s.Showtime)
            .WithMany(s => s.Seats)
            .HasForeignKey(s => s.ShowtimeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Seat)
            .WithMany()
            .HasForeignKey(s => s.SeatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Booking)
            .WithMany()
            .HasForeignKey(s => s.BookingId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
