using System.Diagnostics;
using System.Text.Json;

using CinemaBooking.Application.Common;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CinemaBooking.Api.Errors;

public static class ProblemDetailsSetup
{
    public static IServiceCollection AddCinemaProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = Customize);
        services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory =
            context => new InvalidModelStateResult(context.ModelState));
        services.AddExceptionHandler<AppExceptionHandler>();

        return services;
    }

    private static void Customize(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var status = problem.Status ?? context.HttpContext.Response.StatusCode;

        problem.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
        problem.Extensions.TryAdd("code", CodeFor(status));
        problem.Extensions.TryAdd("retryable", status is StatusCodes.Status429TooManyRequests
            or StatusCodes.Status500InternalServerError
            or StatusCodes.Status502BadGateway
            or StatusCodes.Status503ServiceUnavailable);

        if (status == StatusCodes.Status500InternalServerError)
        {
            problem.Detail = "An unexpected error occurred.";
        }
    }

    private static string CodeFor(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => ErrorCodes.Unauthorized,
        StatusCodes.Status403Forbidden => ErrorCodes.Forbidden,
        StatusCodes.Status404NotFound => ErrorCodes.NotFound,
        StatusCodes.Status429TooManyRequests => ErrorCodes.TooManyRequests,
        >= StatusCodes.Status500InternalServerError => ErrorCodes.InternalError,
        // 400 and the remaining client errors, such as 405 and 415: the request itself is wrong.
        _ => ErrorCodes.ValidationFailed,
    };

    private sealed class InvalidModelStateResult(ModelStateDictionary modelState) : IActionResult
    {
        public async Task ExecuteResultAsync(ActionContext context)
        {
            var validation = new ValidationProblemDetails(modelState);
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = validation.Title,
            };
            problem.Extensions["code"] = ErrorCodes.ValidationFailed;
            // An extension rather than ValidationProblemDetails: MVC's writer drops subclass members.
            problem.Extensions["errors"] = validation.Errors
                .GroupBy(error => ToJsonPath(error.Key), error => error.Value)
                .ToDictionary(field => field.Key, field => field.SelectMany(messages => messages).ToArray());

            context.HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
                .WriteAsync(new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem });
        }

        // MVC keys errors by C# property name; clients know the camelCase JSON name.
        private static string ToJsonPath(string key) =>
            string.Join('.', key.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }
}
