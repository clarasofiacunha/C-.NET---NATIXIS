using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.Api.Data;
using PersonalFinance.Api.DTOs.Goals;
using PersonalFinance.Api.Models;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/goals")]
public sealed class GoalsController(AppDbContext db) : ControllerBase
{
    private const decimal MaxAmount = 9999999999999999.99m;

    // O UserId vem da sessao autenticada, nunca do corpo ou URL do pedido.
    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    [HttpGet]
    [EndpointSummary("List savings goals")]
    [EndpointDescription("Returns the authenticated user's goals, with the nearest deadline first and goals without a deadline last.")]
    public async Task<ActionResult<List<GoalResponseDto>>> GetAll(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var goals = await db.Goals.AsNoTracking()
            .Include(g => g.Account)
            .Where(g => g.UserId == userId)
            .OrderBy(g => g.Deadline == null)
            .ThenBy(g => g.Deadline)
            .ThenBy(g => g.Name)
            .ThenBy(g => g.Id)
            .ToListAsync(cancellationToken);

        return Ok(goals.Select(g => GoalResponseDto.FromModel(g, g.Account?.Name)).ToList());
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get a savings goal")]
    public async Task<ActionResult<GoalResponseDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var goal = await db.Goals.AsNoTracking()
            .Include(g => g.Account)
            .FirstOrDefaultAsync(g => g.Id == id && g.UserId == userId, cancellationToken);

        return goal is null ? NotFound() : Ok(GoalResponseDto.FromModel(goal, goal.Account?.Name));
    }

    [HttpPost]
    [EndpointSummary("Create a savings goal")]
    public async Task<ActionResult<GoalResponseDto>> Create(
        GoalRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        if (!TryValidateRequest(request, out var error)) return BadRequest(new { error });

        var accountName = await FindAccountNameAsync(userId, request.AccountId, cancellationToken);
        if (request.AccountId.HasValue && accountName is null)
            return NotFound(new { error = "Account not found." });

        var goal = new Goal { UserId = userId };
        Apply(goal, request);
        db.Goals.Add(goal);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = goal.Id }, GoalResponseDto.FromModel(goal, accountName));
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Replace a savings goal")]
    public async Task<ActionResult<GoalResponseDto>> Update(
        Guid id, GoalRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        if (!TryValidateRequest(request, out var error)) return BadRequest(new { error });

        var goal = await db.Goals
            .FirstOrDefaultAsync(g => g.Id == id && g.UserId == userId, cancellationToken);
        if (goal is null) return NotFound();

        var accountName = await FindAccountNameAsync(userId, request.AccountId, cancellationToken);
        if (request.AccountId.HasValue && accountName is null)
            return NotFound(new { error = "Account not found." });

        Apply(goal, request);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }

        return Ok(GoalResponseDto.FromModel(goal, accountName));
    }

    [HttpPost("{id:guid}/contributions")]
    [EndpointSummary("Add money to a savings goal")]
    [EndpointDescription(
        "Adds a positive amount to the goal. When fromAccountId is another account than the goal's account, " +
        "the money is transferred between the two accounts (the total balance does not change). " +
        "When it is the goal's account, or omitted, the money is only set aside for the goal.")]
    public async Task<ActionResult<GoalResponseDto>> AddContribution(
        Guid id, GoalContributionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        if (request.Amount is not decimal amount || amount <= 0m || amount > MaxAmount ||
            decimal.Round(amount, 2) != amount)
        {
            return BadRequest(new { error = "The amount must be positive and have at most two decimal places." });
        }

        var goal = await db.Goals
            .FirstOrDefaultAsync(g => g.Id == id && g.UserId == userId, cancellationToken);
        if (goal is null) return NotFound();

        if (goal.CurrentAmount > MaxAmount - amount)
            return BadRequest(new { error = "The saved amount would exceed the allowed limit." });

        var goalAccount = goal.AccountId.HasValue
            ? await db.Accounts.FirstOrDefaultAsync(a => a.Id == goal.AccountId && a.UserId == userId, cancellationToken)
            : null;

        var needsTransfer = request.FromAccountId.HasValue && request.FromAccountId != goal.AccountId;
        if (needsTransfer)
        {
            if (goalAccount is null)
                return BadRequest(new { error = "Link this goal to an account before moving money into it." });

            var fromAccount = await db.Accounts.FirstOrDefaultAsync(
                a => a.Id == request.FromAccountId && a.UserId == userId, cancellationToken);
            if (fromAccount is null) return NotFound(new { error = "Account not found." });

            // Transferencia: o dinheiro sai de uma conta e entra na conta da meta.
            fromAccount.Balance -= amount;
            fromAccount.Version++;
            goalAccount.Balance += amount;
            goalAccount.Version++;
            db.Transfers.Add(new Transfer
            {
                UserId = userId,
                FromAccountId = fromAccount.Id,
                ToAccountId = goalAccount.Id,
                Amount = amount,
                Date = DateTime.UtcNow,
                Description = $"Saved for goal: {goal.Name}",
                GoalId = goal.Id
            });
        }

        goal.CurrentAmount += amount;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "An account or goal was changed at the same time. Please try again." });
        }

        return Ok(GoalResponseDto.FromModel(goal, goalAccount?.Name));
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Delete a savings goal")]
    [EndpointDescription("Deletes the goal. The money stays in the accounts; past transfers are kept.")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var goal = await db.Goals
            .FirstOrDefaultAsync(g => g.Id == id && g.UserId == userId, cancellationToken);
        if (goal is null) return NotFound();

        // As transferencias ficam no historico, apenas sem meta associada.
        var transfers = await db.Transfers.Where(t => t.UserId == userId && t.GoalId == id).ToListAsync(cancellationToken);
        foreach (var transfer in transfers) transfer.GoalId = null;

        db.Goals.Remove(goal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }

        return NoContent();
    }

    private Task<string?> FindAccountNameAsync(Guid userId, Guid? accountId, CancellationToken cancellationToken) =>
        accountId.HasValue
            ? db.Accounts.AsNoTracking()
                .Where(a => a.Id == accountId && a.UserId == userId)
                .Select(a => a.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : Task.FromResult<string?>(null);

    private static void Apply(Goal goal, GoalRequestDto request)
    {
        goal.Name = request.Name!.Trim();
        goal.TargetAmount = request.TargetAmount!.Value;
        goal.CurrentAmount = request.CurrentAmount ?? 0m;
        // Guardado ao meio-dia UTC para a data nao mudar com o fuso horario.
        goal.Deadline = request.Deadline?.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);
        goal.AccountId = request.AccountId;
    }

    private static bool TryValidateRequest(GoalRequestDto request, out string? error)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            error = "The goal name cannot be empty.";
            return false;
        }
        if (request.Name.Trim().Length > 150)
        {
            error = "The name can have at most 150 characters.";
            return false;
        }
        if (request.TargetAmount is not decimal target || target <= 0m || target > MaxAmount ||
            decimal.Round(target, 2) != target)
        {
            error = "The target amount must be positive and have at most two decimal places.";
            return false;
        }
        if (request.CurrentAmount is decimal current &&
            (current < 0m || current > MaxAmount || decimal.Round(current, 2) != current))
        {
            error = "The saved amount cannot be negative and can have at most two decimal places.";
            return false;
        }
        if (request.AccountId == Guid.Empty)
        {
            error = "The selected account is not valid.";
            return false;
        }

        error = null;
        return true;
    }
}
