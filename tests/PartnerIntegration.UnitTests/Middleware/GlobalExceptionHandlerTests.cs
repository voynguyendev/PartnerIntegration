using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using PartnerIntegration.Api.Middleware;
using PartnerIntegration.Application.Exceptions;

namespace PartnerIntegration.UnitTests.Middleware;

public class GlobalExceptionHandlerTests
{
    private readonly GlobalExceptionHandlerMiddleware _sut =
        new(NullLogger<GlobalExceptionHandlerMiddleware>.Instance);

    private static DefaultHttpContext CreateContext()
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        ctx.TraceIdentifier = "test-trace-id";
        return ctx;
    }

    [Fact]
    public async Task TryHandleAsync_ValidationException_Returns400()
    {
        var ctx = CreateContext();
        var ex = new ValidationException(new[] { new ValidationFailure("Amount", "Must be > 0") });

        var handled = await _sut.TryHandleAsync(ctx, ex, CancellationToken.None);

        handled.Should().BeTrue();
        ctx.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task TryHandleAsync_PartnerVerificationException_Returns503()
    {
        var ctx = CreateContext();
        var ex = new PartnerVerificationException("P-1001", "Timeout occurred.");

        var handled = await _sut.TryHandleAsync(ctx, ex, CancellationToken.None);

        handled.Should().BeTrue();
        ctx.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
    }

    [Fact]
    public async Task TryHandleAsync_MessagingException_Returns500()
    {
        var ctx = CreateContext();
        var ex = new MessagingException("Queue unavailable.");

        var handled = await _sut.TryHandleAsync(ctx, ex, CancellationToken.None);

        handled.Should().BeTrue();
        ctx.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task TryHandleAsync_UnknownException_Returns500()
    {
        var ctx = CreateContext();
        var ex = new InvalidOperationException("Something unexpected.");

        var handled = await _sut.TryHandleAsync(ctx, ex, CancellationToken.None);

        handled.Should().BeTrue();
        ctx.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task TryHandleAsync_AnyException_ResponseContainsTraceId()
    {
        var ctx = CreateContext();
        var ex = new Exception("Some error");

        await _sut.TryHandleAsync(ctx, ex, CancellationToken.None);

        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        body.Should().Contain("test-trace-id");
    }

    [Fact]
    public async Task TryHandleAsync_ValidationException_ResponseContainsErrors()
    {
        var ctx = CreateContext();
        var ex = new ValidationException(new[]
        {
            new ValidationFailure("Amount", "Amount must be greater than 0."),
            new ValidationFailure("Currency", "Invalid currency code.")
        });

        await _sut.TryHandleAsync(ctx, ex, CancellationToken.None);

        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        body.Should().Contain("Amount must be greater than 0.");
        body.Should().Contain("Invalid currency code.");
    }
}
