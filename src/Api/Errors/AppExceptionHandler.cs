using CinemaBooking.Application.Common;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CinemaBooking.Api.Errors;

internal sealed class AppExceptionHandler(
    IProblemDetailsService problemDetailsService,
    IOptions<ProblemDetailsOptions> options,
    ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            // The client is gone, so there is nobody to write a body for.
            return true;
        }

        if (exception is not AppException appException)
        {
            return false;
        }

        logger.LogInformation(
            "Request failed with {Code} at {Path}", appException.Code, httpContext.Request.Path.Value);

        var problem = ToProblemDetails(appException);
        httpContext.Response.StatusCode = ErrorStatusMap.StatusFor(appException.Code);
        var context = new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem };

        if (!await problemDetailsService.TryWriteAsync(context))
        {
            // No writer matches the Accept header; an expected error must still keep its status and code.
            options.Value.CustomizeProblemDetails?.Invoke(context);
            await httpContext.Response.WriteAsJsonAsync(
                problem, options: null, contentType: "application/problem+json", cancellationToken);
        }

        return true;
    }

    private static ProblemDetails ToProblemDetails(AppException exception)
    {
        var problem = new ProblemDetails
        {
            Status = ErrorStatusMap.StatusFor(exception.Code),
            Title = exception.Message,
        };

        foreach (var (key, value) in exception.Extensions ?? new Dictionary<string, object?>())
        {
            problem.Extensions[key] = value;
        }

        // Set after the custom pairs so that none of them can replace a contract field.
        problem.Extensions["code"] = exception.Code;
        problem.Extensions["retryable"] = ErrorStatusMap.IsRetryable(exception.Code);
        if (exception.FieldErrors is not null)
        {
            // An extension rather than HttpValidationProblemDetails: MVC's writer drops subclass members.
            problem.Extensions["errors"] = exception.FieldErrors;
        }

        return problem;
    }
}
