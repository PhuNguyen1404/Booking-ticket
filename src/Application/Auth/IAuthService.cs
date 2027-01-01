namespace CinemaBooking.Application.Auth;

public interface IAuthService
{
    Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct);

    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct);

    Task<UserDto> GetMeAsync(int userId, CancellationToken ct);
}
