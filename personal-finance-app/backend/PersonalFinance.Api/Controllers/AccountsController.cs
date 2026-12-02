using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.Application.DTOs.Accounts;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/accounts")]
public sealed class AccountsController(IAccountService accounts) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AccountResponseDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return Ok(await accounts.GetAllAsync(userId, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AccountResponseDto>> GetById(
        Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var account = await accounts.GetByIdAsync(userId, id, cancellationToken);
        return account is null ? NotFound() : Ok(account);
    }

    [HttpPost]
    public async Task<ActionResult<AccountResponseDto>> Create(
        AccountRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await accounts.CreateAsync(userId, request, cancellationToken);
        return MapOperation(result, created: true);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AccountResponseDto>> Update(
        Guid id, AccountRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await accounts.UpdateAsync(userId, id, request, cancellationToken);
        return MapOperation(result, created: false);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await accounts.DeleteAsync(userId, id, cancellationToken);
        return result switch
        {
            AccountDeleteResult.Deleted => NoContent(),
            AccountDeleteResult.NotFound => NotFound(),
            AccountDeleteResult.HasTransactions => Conflict(new
            {
                error = "Cannot delete an account with associated transactions."
            }),
            AccountDeleteResult.HasTransfers => Conflict(new
            {
                error = "Cannot delete an account with associated transfers."
            }),
            AccountDeleteResult.HasRelatedRecords => Conflict(new
            {
                error = "Cannot delete an account with associated transactions or transfers."
            }),
            _ => throw new InvalidOperationException("Unknown account deletion result.")
        };
    }

    private ActionResult<AccountResponseDto> MapOperation(
        AccountOperationResult result, bool created)
    {
        if (result.Status == AccountOperationStatus.Success)
        {
            var account = result.Account
                ?? throw new InvalidOperationException("A successful account operation must return an account.");
            return created
                ? CreatedAtAction(nameof(GetById), new { id = account.Id }, account)
                : Ok(account);
        }

        return result.Status switch
        {
            AccountOperationStatus.InvalidRequest => BadRequest(new { error = result.Error }),
            AccountOperationStatus.NotFound => NotFound(),
            AccountOperationStatus.Conflict => Conflict(new { error = result.Error }),
            _ => throw new InvalidOperationException("Unknown account operation status.")
        };
    }

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
