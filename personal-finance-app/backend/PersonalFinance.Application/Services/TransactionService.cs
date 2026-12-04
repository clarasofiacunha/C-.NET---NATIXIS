using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.DTOs;
using PersonalFinance.Application.DTOs.Transactions;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.Services;

public sealed class TransactionService(
    IApplicationDbContext db) : ITransactionService
{
    public Task<PagedResponse<TransactionResponseDto>> GetAllAsync(
        Guid userId, TransactionQueryParameters query, CancellationToken cancellationToken) =>
        db.ToPagedResponseAsync(
            db.Query<FinanceTransaction>(asNoTracking: true)
                .Where(transaction => transaction.UserId == userId)
                .ApplyFilters(query),
            query,
            cancellationToken);

    public Task<TransactionResponseDto?> GetByIdAsync(
        Guid userId, Guid id, CancellationToken cancellationToken) =>
        db.FirstOrDefaultAsync(db.Query<FinanceTransaction>(asNoTracking: true)
            .Where(transaction => transaction.Id == id && transaction.UserId == userId)
            .Select(transaction => new TransactionResponseDto(
                transaction.Id,
                transaction.AccountId,
                transaction.Account.Name,
                transaction.CategoryId,
                transaction.Category.Name,
                transaction.Amount,
                transaction.Type,
                transaction.Date,
                transaction.Description)), cancellationToken);

    public async Task<TransactionOperationResult> CreateAsync(
        Guid userId, TransactionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var values, out var error))
            return new(TransactionOperationStatus.InvalidRequest, Error: error);

        var references = await GetReferencesAsync(userId, values, cancellationToken);
        if (references is null)
            return new(TransactionOperationStatus.NotFound, Error: "Account or category not found.");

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

        references.Account.Balance += BalanceChange(values.Type, values.Amount);
        references.Account.Version++;
        db.Add(transaction);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConcurrencyException)
        {
            return new(
                TransactionOperationStatus.Conflict,
                Error: "The account was changed at the same time. Please try again.");
        }
        catch (PersistenceConstraintViolationException exception)
            when (exception.Kind == PersistenceConstraintViolationKind.ForeignKey)
        {
            return new(
                TransactionOperationStatus.NotFound,
                Error: "The account or category no longer exists.");
        }

        return new(
            TransactionOperationStatus.Success,
            ToResponse(transaction, references.Account.Name, references.CategoryName));
    }

    public async Task<TransactionOperationResult> UpdateAsync(
        Guid userId, Guid id, TransactionRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var values, out var error))
            return new(TransactionOperationStatus.InvalidRequest, Error: error);

        var transaction = await db.FirstOrDefaultAsync(
            db.Query<FinanceTransaction>()
                .Where(item => item.Id == id && item.UserId == userId),
            cancellationToken);
        if (transaction is null)
            return new(TransactionOperationStatus.NotFound);

        var references = await GetReferencesAsync(userId, values, cancellationToken);
        if (references is null)
            return new(TransactionOperationStatus.NotFound, Error: "Account or category not found.");

        var previousAccount = transaction.AccountId == references.Account.Id
            ? references.Account
            : await db.FirstOrDefaultAsync(
                db.Query<Account>()
                    .Where(account => account.Id == transaction.AccountId && account.UserId == userId),
                cancellationToken);
        if (previousAccount is null)
        {
            return new(
                TransactionOperationStatus.NotFound,
                Error: "The account linked to this transaction was not found.");
        }

        if (previousAccount.Id == references.Account.Id)
        {
            references.Account.Balance += BalanceChange(values.Type, values.Amount)
                - BalanceChange(transaction.Type, transaction.Amount);
            references.Account.Version++;
        }
        else
        {
            previousAccount.Balance -= BalanceChange(transaction.Type, transaction.Amount);
            previousAccount.Version++;
            references.Account.Balance += BalanceChange(values.Type, values.Amount);
            references.Account.Version++;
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
        catch (PersistenceConcurrencyException)
        {
            return new(
                TransactionOperationStatus.Conflict,
                Error: "The account or transaction was changed at the same time. Please try again.");
        }
        catch (PersistenceConstraintViolationException exception)
            when (exception.Kind == PersistenceConstraintViolationKind.ForeignKey)
        {
            return new(
                TransactionOperationStatus.NotFound,
                Error: "The account or category no longer exists.");
        }

        return new(
            TransactionOperationStatus.Success,
            ToResponse(transaction, references.Account.Name, references.CategoryName));
    }

    public async Task<TransactionDeleteStatus> DeleteAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var transaction = await db.FirstOrDefaultAsync(
            db.Query<FinanceTransaction>()
                .Where(item => item.Id == id && item.UserId == userId),
            cancellationToken);
        if (transaction is null)
            return TransactionDeleteStatus.NotFound;

        var account = await db.FirstOrDefaultAsync(
            db.Query<Account>()
                .Where(item => item.Id == transaction.AccountId && item.UserId == userId),
            cancellationToken);
        if (account is null)
            return TransactionDeleteStatus.NotFound;

        account.Balance -= BalanceChange(transaction.Type, transaction.Amount);
        account.Version++;
        db.Remove(transaction);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConcurrencyException)
        {
            return TransactionDeleteStatus.Conflict;
        }

        return TransactionDeleteStatus.Deleted;
    }

    private async Task<TransactionReferences?> GetReferencesAsync(
        Guid userId,
        ValidatedTransactionRequest request,
        CancellationToken cancellationToken)
    {
        var account = await db.FirstOrDefaultAsync(
            db.Query<Account>()
                .Where(item => item.Id == request.AccountId && item.UserId == userId),
            cancellationToken);
        if (account is null)
            return null;

        var categoryName = await db.FirstOrDefaultAsync(db.Query<Category>(asNoTracking: true)
            .Where(category => category.Id == request.CategoryId && category.UserId == userId)
            .Select(category => category.Name), cancellationToken);

        return categoryName is null ? null : new TransactionReferences(account, categoryName);
    }

    private static TransactionResponseDto ToResponse(
        FinanceTransaction transaction, string accountName, string categoryName) =>
        new(
            transaction.Id,
            transaction.AccountId,
            accountName,
            transaction.CategoryId,
            categoryName,
            transaction.Amount,
            transaction.Type,
            transaction.Date,
            transaction.Description);

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static decimal BalanceChange(TransactionType type, decimal amount) =>
        type == TransactionType.Income ? amount : -amount;

    private static bool TryValidateRequest(
        TransactionRequestDto request,
        out ValidatedTransactionRequest values,
        out string? error)
    {
        if (request.AccountId is not Guid accountId || accountId == Guid.Empty
            || request.CategoryId is not Guid categoryId || categoryId == Guid.Empty)
        {
            values = default;
            error = "The account and category must have valid identifiers.";
            return false;
        }

        if (request.Type is not TransactionType type || !Enum.IsDefined(type))
        {
            values = default;
            error = "The type must be Income or Expense.";
            return false;
        }

        if (request.Amount is not decimal amount
            || amount <= 0m
            || amount > 9999999999999999.99m
            || decimal.Round(amount, 2) != amount)
        {
            values = default;
            error = "The amount must be positive and have at most two decimal places.";
            return false;
        }

        if (request.Date is not DateTimeOffset date)
        {
            values = default;
            error = "The date is required.";
            return false;
        }

        if (request.Description?.Length > 500)
        {
            values = default;
            error = "The description cannot exceed 500 characters.";
            return false;
        }

        values = new ValidatedTransactionRequest(accountId, categoryId, amount, type, date);
        error = null;
        return true;
    }

    private sealed record TransactionReferences(Account Account, string CategoryName);

    private readonly record struct ValidatedTransactionRequest(
        Guid AccountId,
        Guid CategoryId,
        decimal Amount,
        TransactionType Type,
        DateTimeOffset Date);
}
