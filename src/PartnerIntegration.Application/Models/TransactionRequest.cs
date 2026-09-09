namespace PartnerIntegration.Application.Models;

public record TransactionRequest
{
    public string PartnerId { get; set; } = string.Empty;
    public string TransactionReference { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
}
