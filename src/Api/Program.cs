using System.Text.Json.Serialization;

using CinemaBooking.Api.Auth;
using CinemaBooking.Api.Errors;
using CinemaBooking.Application;
using CinemaBooking.Infrastructure;
using CinemaBooking.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCinemaProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCinemaAuth(builder.Configuration);
builder.Services.AddHostedService<CinemaBooking.Api.Background.BookingExpirySweeper>();

var app = builder.Build();

await DatabaseInitializer.InitializeAsync(app.Services, CancellationToken.None);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.Run();

public partial class Program;
