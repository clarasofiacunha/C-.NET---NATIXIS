using Microsoft.EntityFrameworkCore;
using PersonalFinance.Api.Data;
using PersonalFinance.Api.DTOs.Goals;
using PersonalFinance.Api.Models;

namespace PersonalFinance.Api.Services;

public sealed class GoalService(AppDbContext db) : IGoalService
{
    private const decimal MaxAmount = 9999999999999999.99m;

    public async Task<List<GoalResponseDto>> GetAllAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var goals = await db.Goals.AsNoTracking()
            .Include(goal => goal.Account)
            .Where(goal => goal.UserId == userId)
            .OrderBy(goal => goal.Deadline == null)
            .ThenBy(goal => goal.Deadline)
            .ThenBy(goal => goal.Name)
            .ThenBy(goal => goal.Id)
            .ToListAsync(cancellationToken);

        return goals
            .Select(goal => GoalResponseDto.FromModel(goal, goal.Account?.Name))
            .ToList();
    }

    public async Task<GoalResponseDto?> GetByIdAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var goal = await db.Goals.AsNoTracking()
            .Include(item => item.Account)
            .FirstOrDefaultAsync(
                item => item.Id == id && item.UserId == userId, cancellationToken);

        return goal is null ? null : GoalResponseDto.FromModel(goal, goal.Account?.Name);
    }

    public async Task<GoalOperationResult<List<GoalContributionResponseDto>>> GetContributionsAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var goalExists = await db.Goals.AsNoTracking()
            .AnyAsync(goal => goal.Id == id && goal.UserId == userId, cancellationToken);
        if (!goalExists)
            return new(GoalOperationStatus.NotFound);

        var contributions = await db.GoalContributions.AsNoTracking()
            .Where(item => item.UserId == userId && item.GoalId == id)
            .OrderByDescending(item => item.Date)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);

        return new(
            GoalOperationStatus.Success,
            contributions.Select(GoalContributionResponseDto.FromModel).ToList());
    }

    public async Task<GoalOperationResult<GoalContributionResponseDto>> UpdateContributionAsync(
        Guid userId,
        Guid id,
        Guid contributionId,
        UpdateGoalContributionRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.Amount is not decimal amount || amount <= 0m || amount > MaxAmount
            || decimal.Round(amount, 2) != amount
            || request.Date is not DateOnly date)
        {
            return new(
                GoalOperationStatus.InvalidRequest,
                Error: "Enter a positive amount with at most two decimal places and a valid date.");
        }

        var goal = await db.Goals.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
        if (goal is null)
            return new(GoalOperationStatus.NotFound);

        var contribution = await db.GoalContributions.FirstOrDefaultAsync(
            item => item.Id == contributionId
                && item.GoalId == id
                && item.UserId == userId,
            cancellationToken);
        if (contribution is null)
            return new(GoalOperationStatus.NotFound);

        var updatedGoalAmount = goal.CurrentAmount - contribution.Amount + amount;
        if (updatedGoalAmount < 0m)
        {
            return new(
                GoalOperationStatus.Conflict,
                Error: "The goal's saved amount is lower than this contribution. Update the goal balance first.");
        }

        if (updatedGoalAmount > MaxAmount)
        {
            return new(
                GoalOperationStatus.InvalidRequest,
                Error: "The saved amount would exceed the allowed limit.");
        }

        if (contribution.TransferId.HasValue)
        {
            var transfer = await db.Transfers
                .Include(item => item.FromAccount)
                .Include(item => item.ToAccount)
                .FirstOrDefaultAsync(
                    item => item.Id == contribution.TransferId && item.UserId == userId,
                    cancellationToken);
            if (transfer is null)
            {
                return new(
                    GoalOperationStatus.Conflict,
                    Error: "The transfer linked to this contribution could not be found.");
            }

            var amountDifference = amount - contribution.Amount;
            transfer.FromAccount.Balance -= amountDifference;
            transfer.FromAccount.Version++;
            transfer.ToAccount.Balance += amountDifference;
            transfer.ToAccount.Version++;
            transfer.Amount = amount;
            transfer.Date = ToUtcDate(date);
        }

        goal.CurrentAmount = updatedGoalAmount;
        contribution.Amount = amount;
        contribution.Date = ToUtcDate(date);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(
                GoalOperationStatus.Conflict,
                Error: "An account or goal was changed at the same time. Please try again.");
        }

        return new(
            GoalOperationStatus.Success,
            GoalContributionResponseDto.FromModel(contribution));
    }

    public async Task<GoalDeleteResult> DeleteContributionAsync(
        Guid userId, Guid id, Guid contributionId, CancellationToken cancellationToken)
    {
        var goal = await db.Goals.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
        if (goal is null)
            return new(GoalOperationStatus.NotFound);

        var contribution = await db.GoalContributions.FirstOrDefaultAsync(
            item => item.Id == contributionId
                && item.GoalId == id
                && item.UserId == userId,
            cancellationToken);
        if (contribution is null)
            return new(GoalOperationStatus.NotFound);
        if (goal.CurrentAmount < contribution.Amount)
        {
            return new(
                GoalOperationStatus.Conflict,
                "The goal's saved amount is lower than this contribution. Update the goal balance first.");
        }

        if (contribution.TransferId.HasValue)
        {
            var transfer = await db.Transfers
                .Include(item => item.FromAccount)
                .Include(item => item.ToAccount)
                .FirstOrDefaultAsync(
                    item => item.Id == contribution.TransferId && item.UserId == userId,
                    cancellationToken);
            if (transfer is null)
            {
                return new(
                    GoalOperationStatus.Conflict,
                    "The transfer linked to this contribution could not be found.");
            }

            transfer.FromAccount.Balance += transfer.Amount;
            transfer.FromAccount.Version++;
            transfer.ToAccount.Balance -= transfer.Amount;
            transfer.ToAccount.Version++;
            db.Transfers.Remove(transfer);
        }

        goal.CurrentAmount -= contribution.Amount;
        db.GoalContributions.Remove(contribution);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(
                GoalOperationStatus.Conflict,
                "An account or goal was changed at the same time. Please try again.");
        }

        return new(GoalOperationStatus.Success);
    }

    public async Task<GoalOperationResult<GoalResponseDto>> CreateAsync(
        Guid userId, GoalRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(GoalOperationStatus.InvalidRequest, Error: error);

        var accountName = await FindAccountNameAsync(
            userId, request.AccountId, cancellationToken);
        if (request.AccountId.HasValue && accountName is null)
            return new(GoalOperationStatus.NotFound, Error: "Account not found.");

        var goal = new Goal { UserId = userId };
        Apply(goal, request);
        db.Goals.Add(goal);
        await db.SaveChangesAsync(cancellationToken);

        return new(
            GoalOperationStatus.Success,
            GoalResponseDto.FromModel(goal, accountName));
    }

    public async Task<GoalOperationResult<GoalResponseDto>> UpdateAsync(
        Guid userId, Guid id, GoalRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryValidateRequest(request, out var error))
            return new(GoalOperationStatus.InvalidRequest, Error: error);

        var goal = await db.Goals.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
        if (goal is null)
            return new(GoalOperationStatus.NotFound);

        var accountName = await FindAccountNameAsync(
            userId, request.AccountId, cancellationToken);
        if (request.AccountId.HasValue && accountName is null)
            return new(GoalOperationStatus.NotFound, Error: "Account not found.");

        Apply(goal, request);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(GoalOperationStatus.NotFound);
        }

        return new(
            GoalOperationStatus.Success,
            GoalResponseDto.FromModel(goal, accountName));
    }

    public async Task<GoalOperationResult<GoalResponseDto>> AddContributionAsync(
        Guid userId,
        Guid id,
        GoalContributionRequestDto request,
        CancellationToken cancellationToken)
    {
        if (request.Amount is not decimal amount || amount <= 0m || amount > MaxAmount
            || decimal.Round(amount, 2) != amount)
        {
            return new(
                GoalOperationStatus.InvalidRequest,
                Error: "The amount must be positive and have at most two decimal places.");
        }

        var goal = await db.Goals.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
        if (goal is null)
            return new(GoalOperationStatus.NotFound);

        if (goal.CurrentAmount > MaxAmount - amount)
        {
            return new(
                GoalOperationStatus.InvalidRequest,
                Error: "The saved amount would exceed the allowed limit.");
        }

        var goalAccount = goal.AccountId.HasValue
            ? await db.Accounts.FirstOrDefaultAsync(
                account => account.Id == goal.AccountId && account.UserId == userId,
                cancellationToken)
            : null;

        var needsTransfer = request.FromAccountId.HasValue
            && request.FromAccountId != goal.AccountId;
        var contributionDate = DateTime.UtcNow;
        string? fromAccountName = request.FromAccountId == goal.AccountId
            ? goalAccount?.Name
            : null;
        Guid? transferId = null;

        if (needsTransfer)
        {
            if (goalAccount is null)
            {
                return new(
                    GoalOperationStatus.InvalidRequest,
                    Error: "Link this goal to an account before moving money into it.");
            }

            var fromAccount = await db.Accounts.FirstOrDefaultAsync(
                account => account.Id == request.FromAccountId && account.UserId == userId,
                cancellationToken);
            if (fromAccount is null)
                return new(GoalOperationStatus.NotFound, Error: "Account not found.");

            fromAccount.Balance -= amount;
            fromAccount.Version++;
            goalAccount.Balance += amount;
            goalAccount.Version++;
            fromAccountName = fromAccount.Name;

            var transfer = new Transfer
            {
                UserId = userId,
                FromAccountId = fromAccount.Id,
                ToAccountId = goalAccount.Id,
                Amount = amount,
                Date = contributionDate,
                Description = $"Saved for goal: {goal.Name}",
                GoalId = goal.Id
            };
            transferId = transfer.Id;
            db.Transfers.Add(transfer);
        }

        goal.CurrentAmount += amount;
        db.GoalContributions.Add(new GoalContribution
        {
            UserId = userId,
            GoalId = goal.Id,
            TransferId = transferId,
            Amount = amount,
            Date = contributionDate,
            FromAccountName = fromAccountName
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(
                GoalOperationStatus.Conflict,
                Error: "An account or goal was changed at the same time. Please try again.");
        }

        return new(
            GoalOperationStatus.Success,
            GoalResponseDto.FromModel(goal, goalAccount?.Name));
    }

    public async Task<GoalDeleteResult> DeleteAsync(
        Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var goal = await db.Goals.FirstOrDefaultAsync(
            item => item.Id == id && item.UserId == userId, cancellationToken);
        if (goal is null)
            return new(GoalOperationStatus.NotFound);

        var transfers = await db.Transfers
            .Where(item => item.UserId == userId && item.GoalId == id)
            .ToListAsync(cancellationToken);
        foreach (var transfer in transfers)
            transfer.GoalId = null;

        var contributions = await db.GoalContributions
            .Where(item => item.UserId == userId && item.GoalId == id)
            .ToListAsync(cancellationToken);
        foreach (var contribution in contributions)
            contribution.GoalId = null;

        db.Goals.Remove(goal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(GoalOperationStatus.NotFound);
        }

        return new(GoalOperationStatus.Success);
    }

    private Task<string?> FindAccountNameAsync(
        Guid userId, Guid? accountId, CancellationToken cancellationToken) =>
        accountId.HasValue
            ? db.Accounts.AsNoTracking()
                .Where(account => account.Id == accountId && account.UserId == userId)
                .Select(account => account.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : Task.FromResult<string?>(null);

    private static void Apply(Goal goal, GoalRequestDto request)
    {
        goal.Name = request.Name!.Trim();
        goal.TargetAmount = request.TargetAmount!.Value;
        goal.CurrentAmount = request.CurrentAmount ?? 0m;
        goal.Deadline = request.Deadline?.ToDateTime(
            new TimeOnly(12, 0), DateTimeKind.Utc);
        goal.AccountId = request.AccountId;
    }

    private static DateTime ToUtcDate(DateOnly date) =>
        date.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc);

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

        if (request.TargetAmount is not decimal target || target <= 0m || target > MaxAmount
            || decimal.Round(target, 2) != target)
        {
            error = "The target amount must be positive and have at most two decimal places.";
            return false;
        }

        if (request.CurrentAmount is decimal current
            && (current < 0m || current > MaxAmount || decimal.Round(current, 2) != current))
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
