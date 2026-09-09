using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PartnerIntegration.Application.Models;
using PartnerIntegration.Application.UseCases;

namespace PartnerIntegration.Api.Controllers;

[ApiController]
[Route("api/v1/partner")]
[Authorize]
[Produces("application/json")]
public class TransactionController : ControllerBase
{
    private readonly ProcessTransactionUseCase _useCase;
    private readonly ILogger<TransactionController> _logger;

    public TransactionController(
        ProcessTransactionUseCase useCase,
        ILogger<TransactionController> logger)
    {
        _useCase = useCase;
        _logger = logger;
    }

    /// <summary>
    /// Submit a partner transaction for processing.
    /// </summary>
    /// <param name="request">The partner transaction payload.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>202 Accepted when transaction is successfully queued.</returns>
    [HttpPost("transactions")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(Models.ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(Models.ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(Models.ApiErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(typeof(Models.ApiErrorResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> SubmitTransaction(
        [FromBody] TransactionRequest request,
        CancellationToken ct)
    {
        _logger.LogInformation("Received transaction {TransactionReference} from partner {PartnerId}",
            request.TransactionReference, request.PartnerId);

        await _useCase.ExecuteAsync(request, ct);

        _logger.LogInformation("Transaction {TransactionReference} queued successfully.", request.TransactionReference);

        return Accepted(new
        {
            Message = "Transaction accepted and queued for processing.",
            TransactionReference = request.TransactionReference
        });
    }
}
