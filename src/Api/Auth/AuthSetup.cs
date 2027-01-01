using System.Globalization;
using System.Text;
using System.Threading.RateLimiting;

using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Infrastructure.Auth;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Net.Http.Headers;

namespace CinemaBooking.Api.Auth;

public static class AuthSetup
{
    private const int MinSigningKeyBytes = 32;
    private const int DefaultAuthPermitPerMinute = 10;

    private static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RateLimitWindow = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddCinemaAuth(this IServiceCollection services, IConfiguration configuration)
    {
        AddJwtAuthentication(services, configuration);
        services.AddAuthorization(o => o.AddPolicy(
            AuthPolicies.Admin, p => p.RequireRole(nameof(UserRole.Admin))));
        AddAuthRateLimiter(services, configuration);

        return services;
    }

    private static void AddJwtAuthentication(IServiceCollection services, IConfiguration configuration)
    {
        // Read now, so that a bad key stops the start instead of failing the first request.
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        if (jwt.SigningKey is null || Encoding.UTF8.GetByteCount(jwt.SigningKey) < MinSigningKeyBytes)
        {
            throw new InvalidOperationException(
                "Configuration 'Jwt:SigningKey' is required and must be at least 32 bytes.");
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<TimeProvider>((options, timeProvider) =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "sub",
                    RoleClaimType = "role",
                    ClockSkew = ClockSkew,
                    // The built-in check reads the system clock; this one follows the injected one.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = timeProvider.GetUtcNow().UtcDateTime;
                        return expires is not null
                            && now < expires.Value + ClockSkew
                            && (notBefore is null || notBefore.Value - ClockSkew <= now);
                    },
                };
                options.Events = CreateEvents();
            });
    }

    private static JwtBearerEvents CreateEvents() => new()
    {
        OnMessageReceived = context =>
        {
            // An Authorization header wins, even a bad one: the cookie is only the fallback.
            if (!context.Request.Headers.ContainsKey(HeaderNames.Authorization))
            {
                context.Token = context.Request.Cookies[AuthCookie.Name];
            }

            return Task.CompletedTask;
        },
        OnChallenge = async context =>
        {
            context.HandleResponse();
            context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
            await WriteProblemAsync(
                context.HttpContext,
                StatusCodes.Status401Unauthorized,
                ErrorCodes.Unauthorized,
                "Authentication is required.");
        },
        OnForbidden = context => WriteProblemAsync(
            context.HttpContext,
            StatusCodes.Status403Forbidden,
            ErrorCodes.Forbidden,
            "You are not allowed to do this."),
    };

    private static void AddAuthRateLimiter(IServiceCollection services, IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:AuthPermitPerMinute", DefaultAuthPermitPerMinute);
        if (permitLimit < 1)
        {
            throw new InvalidOperationException("Configuration 'RateLimiting:AuthPermitPerMinute' must be at least 1.");
        }

        services.AddRateLimiter(options =>
        {
            options.AddPolicy(AuthPolicies.AuthRateLimit, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = RateLimitWindow,
                    QueueLimit = 0,
                }));
            options.OnRejected = OnRejectedAsync;
        });
    }

    private static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken ct)
    {
        var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? (int)Math.Ceiling(retryAfter.TotalSeconds)
            : (int)RateLimitWindow.TotalSeconds;
        context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

        await WriteProblemAsync(
            context.HttpContext,
            StatusCodes.Status429TooManyRequests,
            ErrorCodes.TooManyRequests,
            "Too many requests. Try again later.");
    }

    private static async Task WriteProblemAsync(HttpContext httpContext, int status, string code, string title)
    {
        var problem = new ProblemDetails { Status = status, Title = title };
        problem.Extensions["code"] = code;
        httpContext.Response.StatusCode = status;
        var context = new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem };

        var problemDetails = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        if (!await problemDetails.TryWriteAsync(context))
        {
            // No writer matches the Accept header; the client still needs the code.
            httpContext.RequestServices.GetRequiredService<IOptions<ProblemDetailsOptions>>()
                .Value.CustomizeProblemDetails?.Invoke(context);
            await httpContext.Response.WriteAsJsonAsync(
                problem, options: null, contentType: "application/problem+json", httpContext.RequestAborted);
        }
    }
}
