namespace PartnerIntegration.Application.Exceptions;

public class PartnerVerificationException : Exception
{
    public string PartnerId { get; }

    public PartnerVerificationException(string partnerId, string message)
        : base(message)
    {
        PartnerId = partnerId;
    }

    public PartnerVerificationException(string partnerId, string message, Exception innerException)
        : base(message, innerException)
    {
        PartnerId = partnerId;
    }
}
