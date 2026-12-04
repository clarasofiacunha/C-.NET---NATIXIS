using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.Application.DTOs;
using PersonalFinance.Application.DTOs.Transactions;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/transactions")]
public sealed class TransactionsController(ITransactionService transactions) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<TransactionResponseDto>>> GetAll(
        [FromQuery] TransactionQueryParameters query,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        if (query.Validate() is { } error)
            return BadRequest(new { error });

        return Ok(await transactions.GetAllAsync(userId, query, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransactionResponseDto>> GetById(
        Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var transaction = await transactions.GetByIdAsync(userId, id, cancellationToken);
        return transaction is null ? NotFound() : Ok(transaction);
    }

    [HttpPost]
    public async Task<ActionResult<TransactionResponseDto>> Create(
        TransactionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await transactions.CreateAsync(userId, request, cancellationToken);
        return MapOperation(result, created: true);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TransactionResponseDto>> Update(
        Guid id, TransactionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await transactions.UpdateAsync(userId, id, request, cancellationToken);
        return MapOperation(result, created: false);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return await transactions.DeleteAsync(userId, id, cancellationToken) switch
        {
            TransactionDeleteStatus.Deleted => NoContent(),
            TransactionDeleteStatus.NotFound => NotFound(),
            TransactionDeleteStatus.Conflict => Conflict(new
            {
                error = "The account or transaction was changed at the same time. Please try again."
            }),
            _ => throw new InvalidOperationException("Unknown transaction deletion result.")
        };
    }

    private ActionResult<TransactionResponseDto> MapOperation(
        TransactionOperationResult result, bool created)
    {
        if (result.Status == TransactionOperationStatus.Success)
        {
            var transaction = result.Transaction
                ?? throw new InvalidOperationException(
                    "A successful transaction operation must return a transaction.");
            return created
                ? CreatedAtAction(nameof(GetById), new { id = transaction.Id }, transaction)
                : Ok(transaction);
        }

        return result.Status switch
        {
            TransactionOperationStatus.InvalidRequest => BadRequest(new { error = result.Error }),
            TransactionOperationStatus.NotFound when result.Error is null => NotFound(),
            TransactionOperationStatus.NotFound => NotFound(new { error = result.Error }),
            TransactionOperationStatus.Conflict => Conflict(new { error = result.Error }),
            _ => throw new InvalidOperationException("Unknown transaction operation status.")
        };
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
