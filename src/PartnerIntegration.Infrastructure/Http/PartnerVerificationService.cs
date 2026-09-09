using System.Text.Json;
using Microsoft.Extensions.Logging;
using PartnerIntegration.Application.Exceptions;
using PartnerIntegration.Application.Interfaces;
using PartnerIntegration.Application.Models;

namespace PartnerIntegration.Infrastructure.Http;

public class PartnerVerificationService : IPartnerVerificationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<PartnerVerificationService> _logger;

    public PartnerVerificationService(
        HttpClient httpClient,
        ILogger<PartnerVerificationService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<PartnerVerifyResult> VerifyAsync(string partnerId, CancellationToken ct = default)
    {
        _logger.LogInformation("Verifying partner {PartnerId}...", partnerId);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.GetAsync($"/api/mock/partner-verify/{partnerId}", ct);
        }
        catch (Exception ex) when (ex is TimeoutException or HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "Partner {PartnerId} verification failed after all retries were exhausted.", partnerId);
            throw new PartnerVerificationException(
                partnerId,
                $"Partner verification failed after all retries were exhausted: {ex.Message}",
                ex);
        }

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Partner {PartnerId} verification returned HTTP {StatusCode}", partnerId, response.StatusCode);
            return PartnerVerifyResult.Failure($"Partner API returned {response.StatusCode}.");
        }

        var content = await response.Content.ReadAsStringAsync(ct);
        var result = JsonSerializer.Deserialize<PartnerVerifyApiResponse>(content,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (result?.IsVerified == true)
        {
            _logger.LogInformation("Partner {PartnerId} verified successfully.", partnerId);
            return PartnerVerifyResult.Success();
        }

        return PartnerVerifyResult.Failure("Partner API returned IsVerified=false.");
    }

    private sealed record PartnerVerifyApiResponse(string PartnerId, bool IsVerified, DateTime VerifiedAt);
}
