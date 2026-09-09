namespace PartnerIntegration.Application.Models;

public class PartnerVerifyResult
{
    public bool IsVerified { get; set; }
    public string? Reason { get; set; }

    public static PartnerVerifyResult Success() =>
        new() { IsVerified = true };

    public static PartnerVerifyResult Failure(string reason) =>
        new() { IsVerified = false, Reason = reason };
}
