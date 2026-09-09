using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Moq;
using PartnerIntegration.Application.Exceptions;
using PartnerIntegration.Application.Interfaces;
using PartnerIntegration.Application.Models;
using PartnerIntegration.Application.UseCases;

namespace PartnerIntegration.UnitTests.UseCases;

public class ProcessTransactionUseCaseTests
{
    private readonly Mock<IValidator<TransactionRequest>> _validatorMock = new();
    private readonly Mock<IPartnerVerificationService> _verificationMock = new();
    private readonly Mock<IMessagePublisher> _publisherMock = new();
    private readonly ProcessTransactionUseCase _sut;

    public ProcessTransactionUseCaseTests()
    {
        _sut = new ProcessTransactionUseCase(
            _validatorMock.Object,
            _verificationMock.Object,
            _publisherMock.Object);
    }

    private static TransactionRequest ValidRequest() => new()
    {
        PartnerId = "P-1001",
        TransactionReference = "TXN-99823",
        Amount = 250m,
        Currency = "USD",
        Timestamp = DateTimeOffset.UtcNow
    };

    // ── Validation failures ────────────────────────────────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenValidationFails_ThrowsValidationException()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult(new[]
            {
                new ValidationFailure("Amount", "Amount must be greater than 0.")
            }));

        var act = () => _sut.ExecuteAsync(ValidRequest());

        await act.Should().ThrowAsync<ValidationException>();
        _verificationMock.Verify(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _publisherMock.Verify(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Partner not verified ───────────────────────────────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenPartnerNotVerified_ThrowsPartnerVerificationException()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerVerifyResult.Failure("Partner not found."));

        var act = () => _sut.ExecuteAsync(ValidRequest());

        await act.Should().ThrowAsync<PartnerVerificationException>();
        _publisherMock.Verify(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Partner verification throws ────────────────────────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenVerificationServiceThrows_ThrowsPartnerVerificationException()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("Simulated timeout"));

        var act = () => _sut.ExecuteAsync(ValidRequest());

        (await act.Should().ThrowAsync<PartnerVerificationException>())
            .WithInnerException<TimeoutException>();
        _publisherMock.Verify(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Publish called exactly once on success ─────────────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenAllSucceeds_PublishesExactlyOnce()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerVerifyResult.Success());

        _publisherMock
            .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.ExecuteAsync(ValidRequest());

        _publisherMock.Verify(
            p => p.PublishAsync("partner-transactions", It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── Publisher throws ───────────────────────────────────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenPublishFails_ThrowsMessagingException()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerVerifyResult.Success());

        _publisherMock
            .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("RabbitMQ connection lost"));

        var act = () => _sut.ExecuteAsync(ValidRequest());

        await act.Should().ThrowAsync<MessagingException>();
    }

    // ── Correct queue name used ────────────────────────────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenSuccessful_PublishesToCorrectQueue()
    {
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerVerifyResult.Success());

        _publisherMock
            .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        await _sut.ExecuteAsync(ValidRequest());

        _publisherMock.Verify(
            p => p.PublishAsync(
                It.Is<string>(q => q == "partner-transactions"),
                It.IsAny<TransactionRequest>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── OperationCanceledException must NOT be wrapped ─────────────────────────
    [Fact]
    public async Task ExecuteAsync_WhenVerificationCancelled_PropagatesOperationCanceledException()
    {
        // OperationCanceledException must bubble up as-is so callers can handle cancellation correctly
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException("Request was cancelled"));

        var act = () => _sut.ExecuteAsync(ValidRequest());

        // Should NOT be wrapped in PartnerVerificationException
        await act.Should().ThrowAsync<OperationCanceledException>();
        await act.Should().NotThrowAsync<PartnerVerificationException>();
    }

    [Fact]
    public async Task ExecuteAsync_WhenPublishCancelled_PropagatesOperationCanceledException()
    {
        // Same: cancellation on publish step must not be swallowed as MessagingException
        _validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        _verificationMock
            .Setup(v => v.VerifyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerVerifyResult.Success());

        _publisherMock
            .Setup(p => p.PublishAsync(It.IsAny<string>(), It.IsAny<TransactionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException("Request was cancelled"));

        var act = () => _sut.ExecuteAsync(ValidRequest());

        await act.Should().ThrowAsync<OperationCanceledException>();
        await act.Should().NotThrowAsync<MessagingException>();
    }
}
