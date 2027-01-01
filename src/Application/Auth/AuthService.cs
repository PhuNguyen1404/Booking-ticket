using CinemaBooking.Application.Abstractions;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Entities;
using CinemaBooking.Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CinemaBooking.Application.Auth;

public sealed class AuthService(
    IAppDbContext db,
    IPasswordHasher hasher,
    ITokenIssuer tokenIssuer,
    IDbErrorClassifier errorClassifier,
    TimeProvider timeProvider,
    ILogger<AuthService> logger) : IAuthService, IApplicationService
{
    private static string? s_dummyHash;

    public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var fullName = request.FullName.Trim();
        if (fullName.Length == 0)
        {
            throw new AppException(ErrorCodes.ValidationFailed, "One or more validation errors occurred.")
            {
                FieldErrors = new Dictionary<string, string[]> { ["fullName"] = ["The FullName field is required."] },
            };
        }

        var user = new User
        {
            Email = NormalizeEmail(request.Email),
            FullName = fullName,
            PasswordHash = hasher.Hash(request.Password),
            Role = UserRole.Customer,
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        };
        db.Users.Add(user);

        try
        {
            // No lookup first: only the unique index can decide between two concurrent registrations.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (errorClassifier.IsUniqueViolation(ex))
        {
            throw new AppException(ErrorCodes.EmailTaken, "Email is already registered.");
        }

        logger.LogInformation("Registered user {UserId}", user.Id);

        return ToDto(user);
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user is null)
        {
            // Costs the same as a wrong password, so response time does not reveal which emails exist.
            hasher.Verify(DummyHash(), request.Password);
            throw InvalidCredentials();
        }

        if (!hasher.Verify(user.PasswordHash, request.Password))
        {
            logger.LogInformation("Failed login for user {UserId}", user.Id);
            throw InvalidCredentials();
        }

        var (token, expiresAt) = tokenIssuer.Issue(user);
        logger.LogInformation("User {UserId} logged in", user.Id);

        return new LoginResult(token, expiresAt, ToDto(user));
    }

    public async Task<UserDto> GetMeAsync(int userId, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserDto(u.Id, u.Email, u.FullName, u.Role))
            .FirstOrDefaultAsync(ct)
        ?? throw new AppException(ErrorCodes.Unauthorized, "The account no longer exists.");

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static UserDto ToDto(User user) => new(user.Id, user.Email, user.FullName, user.Role);

    private static AppException InvalidCredentials() =>
        new(ErrorCodes.InvalidCredentials, "Invalid email or password.");

    private string DummyHash() =>
        LazyInitializer.EnsureInitialized(ref s_dummyHash, () => hasher.Hash("dummy-password-for-timing"));
}
