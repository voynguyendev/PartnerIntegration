using FluentAssertions;
using PartnerIntegration.Application.Models;
using PartnerIntegration.Application.Validators;

namespace PartnerIntegration.UnitTests.Validation;

public class TransactionRequestValidatorTests
{
    private readonly TransactionRequestValidator _sut = new();

    private static TransactionRequest ValidRequest() => new()
    {
        PartnerId = "P-1001",
        TransactionReference = "TXN-99823",
        Amount = 250.00m,
        Currency = "USD",
        Timestamp = DateTimeOffset.UtcNow.AddMinutes(-1)
    };

    // ── PartnerId ──────────────────────────────────────────────────────────────
    [Fact]
    public async Task PartnerId_WhenEmpty_ShouldFail()
    {
        var request = ValidRequest() with { PartnerId = "" };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.PartnerId));
    }

    [Fact]
    public async Task PartnerId_WhenProvided_ShouldPass()
    {
        var request = ValidRequest();
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.PartnerId));
    }

    // ── TransactionReference ───────────────────────────────────────────────────
    [Fact]
    public async Task TransactionReference_WhenEmpty_ShouldFail()
    {
        var request = ValidRequest() with { TransactionReference = "" };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.TransactionReference));
    }

    [Fact]
    public async Task TransactionReference_WhenProvided_ShouldPass()
    {
        var request = ValidRequest();
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.TransactionReference));
    }

    // ── Amount ─────────────────────────────────────────────────────────────────
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-999.99)]
    public async Task Amount_WhenZeroOrNegative_ShouldFail(decimal amount)
    {
        var request = ValidRequest() with { Amount = amount };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Amount));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(100)]
    [InlineData(999999.99)]
    public async Task Amount_WhenPositive_ShouldPass(decimal amount)
    {
        var request = ValidRequest() with { Amount = amount };
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.Amount));
    }

    // ── Currency ───────────────────────────────────────────────────────────────
    [Theory]
    [InlineData("")]
    [InlineData("XYZ")]
    [InlineData("ABC")]
    [InlineData("123")]
    public async Task Currency_WhenInvalid_ShouldFail(string currency)
    {
        var request = ValidRequest() with { Currency = currency };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Currency));
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    [InlineData("GBP")]
    [InlineData("VND")]
    [InlineData("JPY")]
    public async Task Currency_WhenValidIso4217_ShouldPass(string currency)
    {
        var request = ValidRequest() with { Currency = currency };
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.Currency));
    }

    // ── Timestamp ──────────────────────────────────────────────────────────────
    [Fact]
    public async Task Timestamp_WhenDefault_ShouldFail()
    {
        var request = ValidRequest() with { Timestamp = default };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Timestamp));
    }

    [Fact]
    public async Task Timestamp_WhenFarFuture_ShouldFail()
    {
        var request = ValidRequest() with { Timestamp = DateTimeOffset.UtcNow.AddHours(1) };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Timestamp));
    }

    [Fact]
    public async Task Timestamp_WhenRecentPast_ShouldPass()
    {
        var request = ValidRequest() with { Timestamp = DateTimeOffset.UtcNow.AddMinutes(-30) };
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.Timestamp));
    }

    // ── Full valid request ─────────────────────────────────────────────────────
    [Fact]
    public async Task AllFieldsValid_ShouldPassCompletely()
    {
        var request = ValidRequest();
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    // ── PartnerId null ─────────────────────────────────────────────────────────
    [Fact]
    public async Task PartnerId_WhenNull_ShouldFail()
    {
        var request = ValidRequest() with { PartnerId = null! };
        var result = await _sut.ValidateAsync(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.PartnerId));
    }

    // ── Timestamp boundary: within allowed future window ───────────────────────
    [Fact]
    public async Task Timestamp_WhenWithinFiveMinuteFutureWindow_ShouldPass()
    {
        // Validator allows up to +5 minutes — +4 min should be valid
        var request = ValidRequest() with { Timestamp = DateTimeOffset.UtcNow.AddMinutes(4) };
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.Timestamp));
    }

    // ── Currency case-insensitive ──────────────────────────────────────────────
    [Theory]
    [InlineData("usd")]
    [InlineData("eur")]
    [InlineData("vnd")]
    public async Task Currency_WhenLowerCase_ShouldPass(string currency)
    {
        // ValidCurrencies uses OrdinalIgnoreCase — lowercase codes should be accepted
        var request = ValidRequest() with { Currency = currency };
        var result = await _sut.ValidateAsync(request);
        result.Errors.Should().NotContain(e => e.PropertyName == nameof(TransactionRequest.Currency));
    }

    // ── Multiple errors reported simultaneously ────────────────────────────────
    [Fact]
    public async Task MultipleInvalidFields_ShouldReportAllErrors()
    {
        var request = new TransactionRequest
        {
            PartnerId = "",
            TransactionReference = "",
            Amount = -1m,
            Currency = "INVALID",
            Timestamp = DateTimeOffset.UtcNow.AddHours(2)
        };

        var result = await _sut.ValidateAsync(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.PartnerId));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.TransactionReference));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Amount));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Currency));
        result.Errors.Should().Contain(e => e.PropertyName == nameof(TransactionRequest.Timestamp));
    }
}
