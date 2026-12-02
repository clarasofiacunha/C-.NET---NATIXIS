using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.DTOs.Accounts;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.Services;

public sealed class AccountService(
    IApplicationDbContext db) : IAccountService
{
    public Task<List<AccountResponseDto>> GetAllAsync(
        Guid userId, CancellationToken cancellationToken) =>
        db.ToListAsync(db.Query<Account>(asNoTracking: true)
            .Where(account => account.UserId == userId)
            .OrderBy(account => account.Name)
            .ThenBy(account => account.Id)
            .Select(account => new AccountResponseDto(
                account.Id, account.Name, account.Type, account.InitialBalance,
                account.Balance, account.CreatedAt)), cancellationToken);

    public Task<AccountResponseDto?> GetByIdAsync(
        Guid userId, Guid id, CancellationToken cancellationToken) =>
        db.FirstOrDefaultAsync(db.Query<Account>(asNoTracking: true)
            .Where(account => account.Id == id && account.UserId == userId)
            .Select(account => new AccountResponseDto(
                account.Id, account.Name, account.Type, account.InitialBalance,
                account.Balance, account.CreatedAt)), cancellationToken);

    public async Task<AccountOperationResult> CreateAsync(
        Guid userId, AccountRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(AccountOperationStatus.InvalidRequest, Error: error);

        var initialBalance = request.InitialBalance!.Value;
        var account = new Account
        {
            UserId = userId,
            Name = request.Name!.Trim(),
            Type = request.Type!.Value,
            InitialBalance = initialBalance,
            Balance = initialBalance
        };
        db.Add(account);
        await db.SaveChangesAsync(cancellationToken);

        return new(AccountOperationStatus.Success, AccountResponseDto.FromModel(account));
    }

    public async Task<AccountOperationResult> UpdateAsync(
        Guid userId, Guid id, AccountRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(AccountOperationStatus.InvalidRequest, Error: error);

        var account = await db.FirstOrDefaultAsync(
            db.Query<Account>().Where(item => item.Id == id && item.UserId == userId),
            cancellationToken);
        if (account is null)
            return new(AccountOperationStatus.NotFound);

        account.Balance += request.InitialBalance!.Value - account.InitialBalance;
        account.InitialBalance = request.InitialBalance.Value;
        account.Name = request.Name!.Trim();
        account.Type = request.Type!.Value;
        account.Version++;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConcurrencyException)
        {
            return new(
                AccountOperationStatus.Conflict,
                Error: "The account was changed at the same time. Please try again.");
        }

        return new(AccountOperationStatus.Success, AccountResponseDto.FromModel(account));
    }

    public async Task<AccountDeleteResult> DeleteAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var account = await db.FirstOrDefaultAsync(
            db.Query<Account>().Where(item => item.Id == id && item.UserId == userId),
            cancellationToken);
        if (account is null)
            return AccountDeleteResult.NotFound;

        if (await db.AnyAsync(
            db.Query<FinanceTransaction>(asNoTracking: true)
                .Where(transaction => transaction.UserId == userId && transaction.AccountId == id),
            cancellationToken))
        {
            return AccountDeleteResult.HasTransactions;
        }

        if (await db.AnyAsync(
            db.Query<Transfer>(asNoTracking: true)
                .Where(transfer => transfer.UserId == userId
                    && (transfer.FromAccountId == id || transfer.ToAccountId == id)),
            cancellationToken))
        {
            return AccountDeleteResult.HasTransfers;
        }

        var linkedGoals = await db.ToListAsync(db.Query<Goal>()
            .Where(goal => goal.UserId == userId && goal.AccountId == id)
            , cancellationToken);
        foreach (var goal in linkedGoals)
            goal.AccountId = null;

        db.Remove(account);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (PersistenceConcurrencyException)
        {
            return AccountDeleteResult.NotFound;
        }
        catch (PersistenceConstraintViolationException exception)
            when (exception.Kind == PersistenceConstraintViolationKind.ForeignKey)
        {
            return AccountDeleteResult.HasRelatedRecords;
        }

        return AccountDeleteResult.Deleted;
    }

    private static bool TryValidateRequest(AccountRequestDto request, out string? error)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            error = "The account name cannot be empty.";
            return false;
        }

        if (request.Type is null || !Enum.IsDefined(request.Type.Value))
        {
            error = "The selected account type is not valid.";
            return false;
        }

        if (request.InitialBalance is null
            || decimal.Round(request.InitialBalance.Value, 2) != request.InitialBalance.Value)
        {
            error = "The initial balance can have at most two decimal places.";
            return false;
        }

        error = null;
        return true;
    }

}
