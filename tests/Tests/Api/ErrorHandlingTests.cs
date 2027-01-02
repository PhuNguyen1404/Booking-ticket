using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;

using CinemaBooking.Api.Errors;
using CinemaBooking.Application.Common;
using CinemaBooking.Domain.Enums;
using CinemaBooking.Tests.Support;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CinemaBooking.Tests.Api;

public sealed class ErrorHandlingTests
{
    private static readonly Dictionary<string, int> ExpectedStatuses = new()
    {
        ["VALIDATION_FAILED"] = 400,
        ["UNAUTHORIZED"] = 401,
        ["INVALID_CREDENTIALS"] = 401,
        ["PAYMENT_DECLINED"] = 402,
        ["FORBIDDEN"] = 403,
        ["NOT_FOUND"] = 404,
        ["EMAIL_TAKEN"] = 409,
        ["SEAT_UNAVAILABLE"] = 409,
        ["SHOWTIME_CLOSED"] = 409,
        ["SHOWTIME_OVERLAP"] = 409,
        ["RESOURCE_IN_USE"] = 409,
        ["BOOKING_NOT_PENDING"] = 409,
        ["BOOKING_EXPIRED"] = 409,
        ["CANCEL_WINDOW_CLOSED"] = 409,
        ["COMBO_UNAVAILABLE"] = 409,
        ["TOO_MANY_REQUESTS"] = 429,
        ["INTERNAL_ERROR"] = 500,
        ["PAYMENT_PROVIDER_ERROR"] = 502,
    };

    [Fact]
    public async Task Unexpected_exception_returns_a_generic_500()
    {
        using var factory = FactoryThrowing(new InvalidOperationException("secret detail"));

        var response = await factory.CreateClient().GetAsync("/__test/throw");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var problem = Parse(body);
        AssertContract(problem, "INTERNAL_ERROR", retryable: true);
        Assert.Equal("An unexpected error occurred.", problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("secret detail", body);
        Assert.DoesNotContain("   at ", body);
    }

    [Fact]
    public async Task App_exception_returns_its_status_code_and_extensions()
    {
        using var factory = FactoryThrowing(SeatUnavailable());

        var response = await factory.CreateClient().GetAsync("/__test/throw");
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        AssertContract(problem, "SEAT_UNAVAILABLE", retryable: true);
        Assert.Equal("x", problem.GetProperty("title").GetString());
        Assert.Equal(1, Assert.Single(problem.GetProperty("unavailableSeatIds").EnumerateArray()).GetInt32());
        Assert.False(problem.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task App_exception_keeps_its_contract_when_the_client_does_not_accept_json()
    {
        using var factory = FactoryThrowing(SeatUnavailable());
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));

        var response = await client.GetAsync("/__test/throw");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        AssertContract(Parse(await response.Content.ReadAsStringAsync()), "SEAT_UNAVAILABLE", retryable: true);
    }

    [Fact]
    public async Task App_exception_field_errors_are_returned_as_errors()
    {
        using var factory = FactoryThrowing(new AppException(ErrorCodes.ValidationFailed, "x")
        {
            FieldErrors = new Dictionary<string, string[]> { ["pageSize"] = ["too large"] },
        });

        var response = await factory.CreateClient().GetAsync("/__test/throw");
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertContract(problem, "VALIDATION_FAILED", retryable: false);
        Assert.Equal("too large", problem.GetProperty("errors").GetProperty("pageSize")[0].GetString());
    }

    [Fact]
    public void Every_error_code_maps_to_its_contract_status()
    {
        var codes = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

        Assert.Equal(ExpectedStatuses.Keys.Order(), codes.Order());
        Assert.All(codes, code => Assert.Equal(ExpectedStatuses[code], ErrorStatusMap.StatusFor(code)));
        Assert.Equal(500, ErrorStatusMap.StatusFor("SOMETHING_ELSE"));
    }

    [Theory]
    [InlineData("{}", "name")]
    [InlineData("{\"name\":", "$.name")]
    [InlineData("{\"name\":\"a\",\"count\":\"many\"}", "$.count")]
    public async Task Model_binding_failure_returns_field_errors(string json, string field)
    {
        using var factory = new CinemaApiFactory();
        factory.ConfigureServices(s => s.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly));

        var response = await factory.CreateClient().PostAsync(
            "/__test/probe", new StringContent(json, Encoding.UTF8, "application/json"));
        var problem = Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertContract(problem, "VALIDATION_FAILED", retryable: false);
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty(field).EnumerateArray());
    }

    [Fact]
    public async Task Unknown_route_returns_not_found_problem_details()
    {
        using var factory = new CinemaApiFactory();

        var response = await factory.CreateClient().GetAsync("/api/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertContract(Parse(await response.Content.ReadAsStringAsync()), "NOT_FOUND", retryable: false);
    }

    [Fact]
    public void Invalid_booking_options_stop_the_host_from_starting()
    {
        using var factory = new CinemaApiFactory();
        factory.Configure(d => d["Booking:HoldMinutes"] = "0");

        var exception = Assert.ThrowsAny<Exception>(() => factory.CreateClient());

        Assert.Contains("Booking:HoldMinutes", exception.Message);
    }

    [Fact]
    public async Task Factory_provides_a_seeded_database_a_fake_clock_and_new_showtimes()
    {
        using var factory = new CinemaApiFactory();
        var startsAt = new DateTime(2030, 1, 20, 12, 0, 0, DateTimeKind.Utc);

        var showtime = await TestData.CreateShowtimeAsync(factory, startsAt);
        var vipIds = await TestData.SeatIdsAsync(factory, showtime.Id, SeatType.Vip, 2);

        Assert.Same(factory.Clock, factory.Services.GetRequiredService<TimeProvider>());
        var seats = await factory.ExecuteDbAsync(db =>
            db.ShowtimeSeats.Where(s => s.ShowtimeId == showtime.Id).ToListAsync());
        Assert.Equal(80, seats.Count);
        Assert.Equal(2, vipIds.Distinct().Count());
        Assert.All(seats.Where(s => vipIds.Contains(s.SeatId)), s => Assert.Equal(110_000, s.PriceVnd));
        Assert.Throws<InvalidOperationException>(() => factory.Configure(_ => { }));
        Assert.Throws<InvalidOperationException>(() => factory.ConfigureServices(_ => { }));
    }

    private static AppException SeatUnavailable() => new(ErrorCodes.SeatUnavailable, "x")
    {
        Extensions = new Dictionary<string, object?> { ["unavailableSeatIds"] = new[] { 1 } },
    };

    private static CinemaApiFactory FactoryThrowing(Exception exception)
    {
        var factory = new CinemaApiFactory();
        factory.ConfigureServices(s => s.AddSingleton<IStartupFilter>(new ThrowingStartupFilter(exception)));
        return factory;
    }

    private static JsonElement Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private static void AssertContract(JsonElement problem, string code, bool retryable)
    {
        Assert.Equal(code, problem.GetProperty("code").GetString());
        Assert.Equal(retryable, problem.GetProperty("retryable").GetBoolean());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    private sealed class ThrowingStartupFilter(Exception exception) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            // Added after the application's own middleware, so its exception handler wraps this one.
            next(app);
            app.Use((context, following) =>
                context.Request.Path == "/__test/throw" ? throw exception : following(context));
        };
    }
}

public sealed record ProbeRequest([Required] string? Name, int Count);

/// <summary>Only registered by the model binding test.</summary>
[ApiController]
[Route("__test/probe")]
public sealed class ProbeController : ControllerBase
{
    [HttpPost]
    public IActionResult Post(ProbeRequest request) => Ok(request);
}
