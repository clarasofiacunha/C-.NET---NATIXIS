using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PersonalFinance.Api.Data;
using PersonalFinance.Api.DTOs.Transactions;
using PersonalFinance.Api.Models;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/transactions")]
public sealed class TransactionsController(AppDbContext db) : ControllerBase
{
    // The authenticated user is the only reliable source of UserId.
    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    [HttpGet]
    public async Task<ActionResult<List<TransactionResponseDto>>> GetAll(
        [FromQuery(Name = "from")] DateOnly? from,
        [FromQuery(Name = "to")] DateOnly? to,
        [FromQuery] TransactionType? type,
        [FromQuery] Guid? accountId,
        [FromQuery] Guid? categoryId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        if (from > to) return BadRequest(new { error = "The start date must be before or equal to the end date." });
        if (type.HasValue && !Enum.IsDefined(type.Value))
            return BadRequest(new { error = "Type must be Income or Expense." });

        var query = db.Transactions.AsNoTracking().Where(t => t.UserId == userId);

        // Range [00:00 UTC on the start date, 00:00 UTC on the day after the end date).
        // Isto inclui todas as horas do ultimo dia e permite usar o indice por data.
        if (from.HasValue)
        {
            var start = from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(t => t.Date >= start);
        }
        if (to.HasValue && to.Value < DateOnly.MaxValue)
        {
            var endExclusive = to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(t => t.Date < endExclusive);
        }
        if (type.HasValue) query = query.Where(t => t.Type == type.Value);
        if (accountId.HasValue) query = query.Where(t => t.AccountId == accountId.Value);
        if (categoryId.HasValue) query = query.Where(t => t.CategoryId == categoryId.Value);

        var transactions = await query
            .OrderByDescending(t => t.Date)
            .ThenBy(t => t.Id)
            .Select(t => new TransactionResponseDto(
                t.Id, t.AccountId, t.Account.Name, t.CategoryId, t.Category.Name,
                t.Amount, t.Type, t.Date, t.Description))
            .ToListAsync(cancellationToken);

        return Ok(transactions);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TransactionResponseDto>> GetById(
        Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var transaction = await db.Transactions.AsNoTracking()
            .Where(t => t.Id == id && t.UserId == userId)
            .Select(t => new TransactionResponseDto(
                t.Id, t.AccountId, t.Account.Name, t.CategoryId, t.Category.Name,
                t.Amount, t.Type, t.Date, t.Description))
            .FirstOrDefaultAsync(cancellationToken);

        return transaction is null ? NotFound() : Ok(transaction);
    }

    [HttpPost]
    public async Task<ActionResult<TransactionResponseDto>> Create(
        TransactionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        if (!TryValidateRequest(request, out var values, out var error))
            return BadRequest(new { error });

        var account = await db.Accounts
            .FirstOrDefaultAsync(a => a.Id == values.AccountId && a.UserId == userId,
                cancellationToken);
        if (account is null) return NotFound(new { error = "Account not found." });

        var category = await db.Categories.AsNoTracking()
            .Where(c => c.Id == values.CategoryId && c.UserId == userId)
            .Select(c => new { c.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (category is null) return NotFound(new { error = "Category not found." });

        var transaction = new FinanceTransaction
        {
            UserId = userId,
            AccountId = values.AccountId,
            CategoryId = values.CategoryId,
            Amount = values.Amount,
            Type = values.Type,
            Date = values.Date.UtcDateTime,
            Description = NormalizeDescription(request.Description)
        };

        account.Balance += BalanceChange(values.Type, values.Amount);
        account.Version++;
        db.Transactions.Add(transaction);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "The account was changed concurrently. Please try again." });
        }
        catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
        {
            return NotFound(new { error = "The account or category no longer exists." });
        }

        return CreatedAtAction(nameof(GetById), new { id = transaction.Id },
            ToResponse(transaction, account.Name, category.Name));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TransactionResponseDto>> Update(
        Guid id, TransactionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();
        if (!TryValidateRequest(request, out var values, out var error))
            return BadRequest(new { error });

        var transaction = await db.Transactions
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken);
        if (transaction is null) return NotFound();

        var account = await db.Accounts
            .FirstOrDefaultAsync(a => a.Id == values.AccountId && a.UserId == userId,
                cancellationToken);
        if (account is null) return NotFound(new { error = "Account not found." });

        var category = await db.Categories.AsNoTracking()
            .Where(c => c.Id == values.CategoryId && c.UserId == userId)
            .Select(c => new { c.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (category is null) return NotFound(new { error = "Category not found." });

        var previousAccount = transaction.AccountId == account.Id
            ? account
            : await db.Accounts.FirstOrDefaultAsync(
                a => a.Id == transaction.AccountId && a.UserId == userId, cancellationToken);
        if (previousAccount is null)
            return NotFound(new { error = "The account associated with the transaction was not found." });

        if (previousAccount.Id == account.Id)
        {
            account.Balance += BalanceChange(values.Type, values.Amount)
                - BalanceChange(transaction.Type, transaction.Amount);
            account.Version++;
        }
        else
        {
            previousAccount.Balance -= BalanceChange(transaction.Type, transaction.Amount);
            previousAccount.Version++;
            account.Balance += BalanceChange(values.Type, values.Amount);
            account.Version++;
        }

        transaction.AccountId = values.AccountId;
        transaction.CategoryId = values.CategoryId;
        transaction.Amount = values.Amount;
        transaction.Type = values.Type;
        transaction.Date = values.Date.UtcDateTime;
        transaction.Description = NormalizeDescription(request.Description);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "The account or transaction was changed concurrently. Please try again." });
        }
        catch (DbUpdateException ex) when (IsForeignKeyViolation(ex))
        {
            return NotFound(new { error = "The account or category no longer exists." });
        }

        return Ok(ToResponse(transaction, account.Name, category.Name));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var transaction = await db.Transactions
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken);
        if (transaction is null) return NotFound();

        var account = await db.Accounts
            .FirstOrDefaultAsync(a => a.Id == transaction.AccountId && a.UserId == userId,
                cancellationToken);
        if (account is null)
            return NotFound(new { error = "The account associated with the transaction was not found." });

        account.Balance -= BalanceChange(transaction.Type, transaction.Amount);
        account.Version++;
        db.Transactions.Remove(transaction);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "The account or transaction was changed concurrently. Please try again." });
        }

        return NoContent();
    }

    private static TransactionResponseDto ToResponse(
        FinanceTransaction t, string accountName, string categoryName) =>
        new(t.Id, t.AccountId, accountName, t.CategoryId, categoryName,
            t.Amount, t.Type, t.Date, t.Description);

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static decimal BalanceChange(TransactionType type, decimal amount) =>
        type == TransactionType.Income ? amount : -amount;

    private static bool IsForeignKeyViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        { SqlState: PostgresErrorCodes.ForeignKeyViolation };

    private static bool TryValidateRequest(
        TransactionRequestDto request,
        out ValidatedTransactionRequest values,
        out string? error)
    {
        if (request.AccountId is not Guid accountId || accountId == Guid.Empty ||
            request.CategoryId is not Guid categoryId || categoryId == Guid.Empty)
        {
            values = default;
            error = "Account and category must have valid identifiers.";
            return false;
        }
        if (request.Type is not TransactionType type || !Enum.IsDefined(type))
        {
            values = default;
            error = "Type must be Income or Expense.";
            return false;
        }
        if (request.Amount is not decimal amount || amount <= 0m ||
            amount > 9999999999999999.99m ||
            decimal.Round(amount, 2) != amount)
        {
            values = default;
            error = "Amount must be positive and have at most two decimal places.";
            return false;
        }
        if (request.Date is not DateTimeOffset date)
        {
            values = default;
            error = "Date is required.";
            return false;
        }
        if (request.Description?.Length > 500)
        {
            values = default;
            error = "Description cannot exceed 500 characters.";
            return false;
        }

        values = new ValidatedTransactionRequest(accountId, categoryId, amount, type, date);
        error = null;
        return true;
    }

    private readonly record struct ValidatedTransactionRequest(
        Guid AccountId,
        Guid CategoryId,
        decimal Amount,
        TransactionType Type,
        DateTimeOffset Date);
}
