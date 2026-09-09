using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace PartnerIntegration.Infrastructure.Http;

/// <summary>
/// Mock Partner Verification API — simulates a real external service.
/// Returns valid response 70% of the time, throws TimeoutException 30% of the time.
/// Required by spec: "in the same solution/project".
/// </summary>
[ApiController]
[Route("api/mock")]
public class MockPartnerVerifyController : ControllerBase
{
    private readonly ILogger<MockPartnerVerifyController> _logger;

    public MockPartnerVerifyController(ILogger<MockPartnerVerifyController> logger)
    {
        _logger = logger;
    }

    [HttpGet("partner-verify/{partnerId}")]
    public IActionResult VerifyPartner([FromRoute] string partnerId)
    {
        var roll = Random.Shared.NextDouble();

        if (roll < 0.30)
        {
            _logger.LogWarning("MockPartnerVerifyApi: Simulating timeout for partner {PartnerId} (roll={Roll:F2})", partnerId, roll);
            throw new TimeoutException($"Simulated timeout for partner '{partnerId}'.");
        }

        _logger.LogInformation("MockPartnerVerifyApi: Partner {PartnerId} verified successfully (roll={Roll:F2})", partnerId, roll);

        return Ok(new
        {
            PartnerId = partnerId,
            IsVerified = true,
            VerifiedAt = DateTime.UtcNow
        });
    }
}
