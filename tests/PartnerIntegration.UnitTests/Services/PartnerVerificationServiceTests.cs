using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging.Abstractions;
using PartnerIntegration.Application.Exceptions;
using PartnerIntegration.Infrastructure.Http;
using Polly;

namespace PartnerIntegration.UnitTests.Services;

/// <summary>
/// Tests for PartnerVerificationService — uses a custom HttpMessageHandler
/// to control HTTP responses without making real network calls.
/// </summary>
public class PartnerVerificationServiceTests
{
    private static PartnerVerificationService CreateSut(HttpMessageHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://mock-partner-api")
        };
        return new PartnerVerificationService(httpClient, NullLogger<PartnerVerificationService>.Instance);
    }

    [Fact]
    public async Task VerifyAsync_WhenApiReturnsOk_ReturnsVerifiedTrue()
    {
        var response = new { PartnerId = "P-1001", IsVerified = true, VerifiedAt = DateTime.UtcNow };
        var handler = new StaticResponseHandler(HttpStatusCode.OK, JsonSerializer.Serialize(response));
        var sut = CreateSut(handler);

        var result = await sut.VerifyAsync("P-1001");

        result.IsVerified.Should().BeTrue();
    }

    [Fact]
    public async Task VerifyAsync_WhenApiReturnsNonSuccess_ReturnsVerifiedFalse()
    {
        var handler = new StaticResponseHandler(HttpStatusCode.InternalServerError, "error");
        var sut = CreateSut(handler);

        var result = await sut.VerifyAsync("P-1001");

        result.IsVerified.Should().BeFalse();
        result.Reason.Should().Contain("InternalServerError");
    }

    [Fact]
    public async Task VerifyAsync_WhenApiReturnsIsVerifiedFalse_ReturnsVerifiedFalse()
    {
        var response = new { PartnerId = "P-999", IsVerified = false, VerifiedAt = DateTime.UtcNow };
        var handler = new StaticResponseHandler(HttpStatusCode.OK, JsonSerializer.Serialize(response));
        var sut = CreateSut(handler);

        var result = await sut.VerifyAsync("P-999");

        result.IsVerified.Should().BeFalse();
    }

    [Fact]
    public async Task VerifyAsync_WithPollyRetry_SucceedsAfterTimeouts()
    {
        // Simulate 2 timeouts, then success
        var response = new { PartnerId = "P-1001", IsVerified = true };
        var handler = new TimeoutThenSuccessHandler(2, JsonSerializer.Serialize(response));
        var sut = CreateSutWithPolly(handler);

        var result = await sut.VerifyAsync("P-1001");

        result.IsVerified.Should().BeTrue();
        handler.TotalCalls.Should().Be(3); // 2 fails + 1 success
    }

    [Fact]
    public async Task VerifyAsync_WithPollyRetry_ThrowsAfterMaxRetries()
    {
        // Simulate 5 timeouts (more than the 3 retries allowed)
        var response = new { PartnerId = "P-1001", IsVerified = true };
        var handler = new TimeoutThenSuccessHandler(5, JsonSerializer.Serialize(response));
        var sut = CreateSutWithPolly(handler);

        var act = () => sut.VerifyAsync("P-1001");

        await act.Should().ThrowAsync<PartnerVerificationException>();
        handler.TotalCalls.Should().Be(4); // 1 initial + 3 retries
    }

    // ── HttpRequestException wrapping ──────────────────────────────────────────
    [Fact]
    public async Task VerifyAsync_WhenHttpRequestExceptionThrown_WrapsAsPartnerVerificationException()
    {
        // Simulates network failure (DNS failure, connection refused, etc.)
        var handler = new ThrowingHandler(new HttpRequestException("Connection refused"));
        var sut = CreateSut(handler);

        var act = () => sut.VerifyAsync("P-1001");

        (await act.Should().ThrowAsync<PartnerVerificationException>())
            .WithInnerException<HttpRequestException>();
    }

    // ── TaskCanceledException wrapping ─────────────────────────────────────────
    [Fact]
    public async Task VerifyAsync_WhenTaskCanceledExceptionThrown_WrapsAsPartnerVerificationException()
    {
        // Simulates HttpClient.Timeout exceeded (client-side timeout)
        var handler = new ThrowingHandler(new TaskCanceledException("HttpClient timeout"));
        var sut = CreateSut(handler);

        var act = () => sut.VerifyAsync("P-1001");

        (await act.Should().ThrowAsync<PartnerVerificationException>())
            .WithInnerException<TaskCanceledException>();
    }

    // ── Helper: DI setup for Polly ──────────────────────────────────────────
    private static PartnerVerificationService CreateSutWithPolly(HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        
        services.AddHttpClient<PartnerVerificationService>(client =>
        {
            client.BaseAddress = new Uri("http://mock-partner-api");
            client.Timeout = TimeSpan.FromSeconds(10);
        })
        .ConfigurePrimaryHttpMessageHandler(() => handler)
        .AddResilienceHandler("partner-verify-pipeline", pipeline =>
        {
            // Same resilience configuration as production code
            pipeline.AddTimeout(TimeSpan.FromSeconds(1.5));
            pipeline.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Constant, // Use constant in tests to speed up
                Delay = TimeSpan.FromMilliseconds(10), // Short delay for fast tests
                ShouldHandle = static args =>
                    ValueTask.FromResult(args.Outcome.Exception is TimeoutException)
            });
        });

        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<PartnerVerificationService>();
    }

    // ── Helper: controllable HttpMessageHandler ────────────────────────────────

    private sealed class StaticResponseHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _content;

        public StaticResponseHandler(HttpStatusCode statusCode, string content)
        {
            _statusCode = statusCode;
            _content = content;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_content, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class TimeoutThenSuccessHandler : HttpMessageHandler
    {
        private readonly int _timeoutsBeforeSuccess;
        private int _callCount;
        private readonly string _successContent;

        public int TotalCalls => _callCount;

        public TimeoutThenSuccessHandler(int timeoutsBeforeSuccess, string successContent)
        {
            _timeoutsBeforeSuccess = timeoutsBeforeSuccess;
            _successContent = successContent;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            _callCount++;

            if (_callCount <= _timeoutsBeforeSuccess)
                throw new TimeoutException($"Simulated timeout on call #{_callCount}");

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_successContent, Encoding.UTF8, "application/json")
            });
        }
    }

    /// <summary>
    /// Always throws the given exception — used to test wrapping of HttpRequestException,
    /// TaskCanceledException, etc. without needing Polly retry pipeline.
    /// </summary>
    private sealed class ThrowingHandler : HttpMessageHandler
    {
        private readonly Exception _exception;

        public ThrowingHandler(Exception exception) => _exception = exception;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => throw _exception;
    }
}
