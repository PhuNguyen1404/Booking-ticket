using System.ComponentModel.DataAnnotations;

using CinemaBooking.Domain.Enums;

namespace CinemaBooking.Application.Auth;

// The attributes stay on the constructor parameters: MVC rejects validation metadata on record properties.
public sealed record RegisterRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [Required, MaxLength(100)] string FullName);

public sealed record LoginRequest([Required] string Email, [Required] string Password);

public sealed record UserDto(int Id, string Email, string FullName, UserRole Role);

public sealed record LoginResult(string AccessToken, DateTime ExpiresAt, UserDto User);
