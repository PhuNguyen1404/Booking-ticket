using CinemaBooking.Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace CinemaBooking.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<Movie> Movies { get; }

    DbSet<MovieCastMember> MovieCastMembers { get; }

    DbSet<Auditorium> Auditoriums { get; }

    DbSet<Seat> Seats { get; }

    DbSet<Showtime> Showtimes { get; }

    DbSet<ShowtimeSeat> ShowtimeSeats { get; }

    DbSet<Booking> Bookings { get; }

    DbSet<BookingSeat> BookingSeats { get; }

    DbSet<Payment> Payments { get; }

    DbSet<Combo> Combos { get; }

    DbSet<BookingCombo> BookingCombos { get; }

    DatabaseFacade Database { get; }

    ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
