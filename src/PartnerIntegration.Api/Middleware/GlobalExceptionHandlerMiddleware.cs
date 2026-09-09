using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using PartnerIntegration.Api.Models;
using PartnerIntegration.Application.Exceptions;
using Polly.CircuitBreaker;

namespace PartnerIntegration.Api.Middleware;

public sealed class GlobalExceptionHandlerMiddleware : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;

    public GlobalExceptionHandlerMiddleware(ILogger<GlobalExceptionHandlerMiddleware> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, message, errors) = MapException(exception);

        _logger.LogError(exception,
            "Unhandled exception. TraceId={TraceId}, StatusCode={StatusCode}, Message={Message}",
            httpContext.TraceIdentifier, statusCode, message);

        var errorResponse = new ApiErrorResponse
        {
            TraceId = httpContext.TraceIdentifier,
            StatusCode = statusCode,
            Message = message,
            Errors = errors
        };

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = "application/json";

        await httpContext.Response.WriteAsJsonAsync(errorResponse, cancellationToken);

        return true;
    }

    private static (int statusCode, string message, IEnumerable<string> errors) MapException(Exception exception)
    {
        return exception switch
        {
            ValidationException ve => (
                StatusCodes.Status400BadRequest,
                "One or more validation errors occurred.",
                ve.Errors.Select(e => e.ErrorMessage)),

            PartnerVerificationException =>  (
                StatusCodes.Status503ServiceUnavailable,
                "Partner verification service is currently unavailable. Please retry later.",
                Enumerable.Empty<string>()),

            BrokenCircuitException => (
                StatusCodes.Status503ServiceUnavailable,
                "Partner verification service is temporarily unavailable (circuit open). Please retry later.",
                Enumerable.Empty<string>()),

            MessagingException => (
                StatusCodes.Status500InternalServerError,
                "Failed to queue the transaction. Please retry later.",
                Enumerable.Empty<string>()),

            _ => (
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred. Please contact support.",
                Enumerable.Empty<string>())
        };
    }
}
