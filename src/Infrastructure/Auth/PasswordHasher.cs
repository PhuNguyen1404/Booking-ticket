using CinemaBooking.Application.Abstractions;
using CinemaBooking.Domain.Entities;

using Microsoft.AspNetCore.Identity;

namespace CinemaBooking.Infrastructure.Auth;

public sealed class PasswordHasher : IPasswordHasher
{
    // The Identity hasher never reads the user argument, so none is passed.
    private readonly PasswordHasher<User> _inner = new();

    public string Hash(string password) => _inner.HashPassword(null!, password);

    public bool Verify(string hash, string password) =>
        _inner.VerifyHashedPassword(null!, hash, password)
            is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
}
