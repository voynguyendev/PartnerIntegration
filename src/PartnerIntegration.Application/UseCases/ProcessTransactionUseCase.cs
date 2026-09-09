using FluentValidation;
using PartnerIntegration.Application.Exceptions;
using PartnerIntegration.Application.Interfaces;
using PartnerIntegration.Application.Models;

namespace PartnerIntegration.Application.UseCases;

public class ProcessTransactionUseCase
{
    private readonly IValidator<TransactionRequest> _validator;
    private readonly IPartnerVerificationService _verificationService;
    private readonly IMessagePublisher _messagePublisher;

    private const string QueueName = "partner-transactions";

    public ProcessTransactionUseCase(
        IValidator<TransactionRequest> validator,
        IPartnerVerificationService verificationService,
        IMessagePublisher messagePublisher)
    {
        _validator = validator;
        _verificationService = verificationService;
        _messagePublisher = messagePublisher;
    }

    public async Task ExecuteAsync(TransactionRequest request, CancellationToken ct = default)
    {
        // Step 1: Validate payload
        var validationResult = await _validator.ValidateAsync(request, ct);
        if (!validationResult.IsValid)
            throw new ValidationException(validationResult.Errors);

        // Step 2: Verify partner identity
        PartnerVerifyResult verifyResult;
        try
        {
            verifyResult = await _verificationService.VerifyAsync(request.PartnerId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PartnerVerificationException(
                request.PartnerId,
                $"Partner verification service is unavailable for partner '{request.PartnerId}'.",
                ex);
        }

        if (!verifyResult.IsVerified)
            throw new PartnerVerificationException(
                request.PartnerId,
                verifyResult.Reason ?? $"Partner '{request.PartnerId}' could not be verified.");

        // Step 3: Publish to message queue
        try
        {
            await _messagePublisher.PublishAsync(QueueName, request, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new MessagingException(
                $"Failed to queue transaction '{request.TransactionReference}'.", ex);
        }
    }
}
