using CinemaBooking.Domain.Entities;

namespace CinemaBooking.Application.Abstractions;

public interface ITokenIssuer
{
    (string Token, DateTime ExpiresAt) Issue(User user);
}
