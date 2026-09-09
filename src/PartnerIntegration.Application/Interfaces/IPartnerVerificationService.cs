using PartnerIntegration.Application.Models;

namespace PartnerIntegration.Application.Interfaces;

public interface IPartnerVerificationService
{
    Task<PartnerVerifyResult> VerifyAsync(string partnerId, CancellationToken ct = default);
}
