using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using PartnerIntegration.Application.Interfaces;
using PartnerIntegration.Infrastructure.Http;
using PartnerIntegration.Infrastructure.Messaging;
using Polly;
using RabbitMQ.Client;

namespace PartnerIntegration.Infrastructure.Extensions;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddPartnerVerificationHttpClient(configuration);
        services.AddRabbitMq(configuration);

        services.AddScoped<IMessagePublisher, RabbitMqPublisher>();
        services.AddScoped<IPartnerVerificationService, PartnerVerificationService>();

        return services;
    }

    private static IServiceCollection AddPartnerVerificationHttpClient(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var baseUrl = configuration["MockPartnerApi:BaseUrl"]
            ?? throw new InvalidOperationException("MockPartnerApi:BaseUrl is not configured.");

        services.AddHttpClient<PartnerVerificationService>(client =>
        {
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(10); // overall client timeout
        })
        .AddResilienceHandler("partner-verify-pipeline", pipeline =>
        {
            // 1) Per-attempt timeout: 1.5s
            pipeline.AddTimeout(TimeSpan.FromSeconds(1.5));

            // 2) Retry: 3 attempts, exponential backoff with jitter
            pipeline.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                Delay = TimeSpan.FromMilliseconds(200),
                ShouldHandle = static args =>
                    ValueTask.FromResult(
                        args.Outcome.Exception is TimeoutException
                        or HttpRequestException
                        or TaskCanceledException)
            });

            // 3) Circuit Breaker: opens after 50% failure rate over 5 requests
            pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                MinimumThroughput = 5,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(30)
            });
        });

        return services;
    }

    private static IServiceCollection AddRabbitMq(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IConnection>(_ =>
        {
            var factory = new ConnectionFactory
            {
                HostName = configuration["RabbitMq:HostName"] ?? "localhost",
                UserName = configuration["RabbitMq:UserName"] ?? "guest",
                Password = configuration["RabbitMq:Password"] ?? "guest",
                Port = int.TryParse(configuration["RabbitMq:Port"], out var port) ? port : 5672
            };
            return factory.CreateConnectionAsync().GetAwaiter().GetResult();
        });

        return services;
    }
}
