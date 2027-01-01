using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CinemaBooking.Infrastructure.Persistence.Configurations;

internal sealed class BookingSeatConfiguration : IEntityTypeConfiguration<BookingSeat>
{
    public void Configure(EntityTypeBuilder<BookingSeat> builder)
    {
        builder.HasKey(s => new { s.BookingId, s.SeatId });

        builder.HasOne(s => s.Booking)
            .WithMany(b => b.Seats)
            .HasForeignKey(s => s.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.Seat)
            .WithMany()
            .HasForeignKey(s => s.SeatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Showtime>()
            .WithMany()
            .HasForeignKey(s => s.ShowtimeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
