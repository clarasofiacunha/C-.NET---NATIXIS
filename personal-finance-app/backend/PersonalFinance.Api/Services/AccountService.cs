using Microsoft.EntityFrameworkCore;
using Npgsql;
using PersonalFinance.Api.Data;
using PersonalFinance.Api.DTOs.Accounts;
using PersonalFinance.Api.Models;

namespace PersonalFinance.Api.Services;

public sealed class AccountService(AppDbContext db) : IAccountService
{
    public Task<List<AccountResponseDto>> GetAllAsync(
        Guid userId, CancellationToken cancellationToken) =>
        db.Accounts.AsNoTracking()
            .Where(account => account.UserId == userId)
            .OrderBy(account => account.Name)
            .ThenBy(account => account.Id)
            .Select(account => new AccountResponseDto(
                account.Id, account.Name, account.Type, account.InitialBalance,
                account.Balance, account.CreatedAt))
            .ToListAsync(cancellationToken);

    public Task<AccountResponseDto?> GetByIdAsync(
        Guid userId, Guid id, CancellationToken cancellationToken) =>
        db.Accounts.AsNoTracking()
            .Where(account => account.Id == id && account.UserId == userId)
            .Select(account => new AccountResponseDto(
                account.Id, account.Name, account.Type, account.InitialBalance,
                account.Balance, account.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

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
        db.Accounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);

        return new(AccountOperationStatus.Success, AccountResponseDto.FromModel(account));
    }

    public async Task<AccountOperationResult> UpdateAsync(
        Guid userId, Guid id, AccountRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(AccountOperationStatus.InvalidRequest, Error: error);

        var account = await db.Accounts.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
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
        catch (DbUpdateConcurrencyException)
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
        var account = await db.Accounts.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
        if (account is null)
            return AccountDeleteResult.NotFound;

        if (await db.Transactions.AnyAsync(
            transaction => transaction.UserId == userId && transaction.AccountId == id,
            cancellationToken))
        {
            return AccountDeleteResult.HasTransactions;
        }

        if (await db.Transfers.AnyAsync(
            transfer => transfer.UserId == userId
                && (transfer.FromAccountId == id || transfer.ToAccountId == id),
            cancellationToken))
        {
            return AccountDeleteResult.HasTransfers;
        }

        var linkedGoals = await db.Goals
            .Where(goal => goal.UserId == userId && goal.AccountId == id)
            .ToListAsync(cancellationToken);
        foreach (var goal in linkedGoals)
            goal.AccountId = null;

        db.Accounts.Remove(account);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return AccountDeleteResult.NotFound;
        }
        catch (DbUpdateException exception) when (IsForeignKeyViolation(exception))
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

    private static bool IsForeignKeyViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation
        };
}
