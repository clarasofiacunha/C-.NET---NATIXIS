using Microsoft.EntityFrameworkCore;
using PersonalFinance.Application.DTOs.Development;
using PersonalFinance.Application.Services;
using PersonalFinance.Domain.Models;
using PersonalFinance.Infrastructure.Persistence;

namespace PersonalFinance.Infrastructure.Diagnostics;

public sealed class DevelopmentDiagnosticsService(AppDbContext db)
    : IDevelopmentDiagnosticsService
{
    public async Task<DevelopmentDatabaseCountsDto> GetDatabaseCountsAsync(
        CancellationToken cancellationToken) =>
        new(
            await db.Users.CountAsync(cancellationToken),
            await db.Accounts.CountAsync(cancellationToken),
            await db.Categories.CountAsync(cancellationToken),
            await db.Transactions.CountAsync(cancellationToken),
            await db.Budgets.CountAsync(cancellationToken),
            await db.Goals.CountAsync(cancellationToken));

    public async Task<IReadOnlyList<DevelopmentUserDto>> GetUsersAsync(
        CancellationToken cancellationToken) =>
        await db.Users.AsNoTracking()
            .OrderBy(user => user.Name)
            .Select(user => new DevelopmentUserDto(
                user.Id, user.Name, user.Email, user.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DevelopmentAccountDto>> GetAccountsAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await db.Accounts.AsNoTracking()
            .Where(account => account.UserId == userId)
            .OrderBy(account => account.Name)
            .Select(account => new DevelopmentAccountDto(
                account.Id,
                account.Name,
                account.Type,
                account.InitialBalance,
                account.Balance,
                account.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DevelopmentCategoryDto>> GetCategoriesAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .Where(category => category.UserId == userId)
            .OrderBy(category => category.Name)
            .Select(category => new DevelopmentCategoryDto(
                category.Id, category.Name, category.Type))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DevelopmentTransactionDto>> GetTransactionsAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await db.Transactions.AsNoTracking()
            .Where(transaction => transaction.UserId == userId)
            .OrderByDescending(transaction => transaction.Date)
            .ThenBy(transaction => transaction.Id)
            .Take(50)
            .Select(transaction => new DevelopmentTransactionDto(
                transaction.Id,
                transaction.Date,
                transaction.Type,
                transaction.Amount,
                transaction.Description,
                transaction.AccountId,
                transaction.Account.Name,
                transaction.CategoryId,
                transaction.Category.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DevelopmentBudgetDto>> GetBudgetsAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await db.Budgets.AsNoTracking()
            .Where(budget => budget.UserId == userId)
            .OrderByDescending(budget => budget.Year)
            .ThenByDescending(budget => budget.Month)
            .Select(budget => new DevelopmentBudgetDto(
                budget.Id,
                budget.Year,
                budget.Month,
                budget.LimitAmount,
                budget.CategoryId,
                budget.Category.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DevelopmentGoalDto>> GetGoalsAsync(
        Guid userId, CancellationToken cancellationToken) =>
        await db.Goals.AsNoTracking()
            .Where(goal => goal.UserId == userId)
            .OrderBy(goal => goal.Deadline)
            .Select(goal => new DevelopmentGoalDto(
                goal.Id,
                goal.Name,
                goal.TargetAmount,
                goal.CurrentAmount,
                goal.Deadline))
            .ToListAsync(cancellationToken);

    public async Task<DevelopmentDashboardDto?> GetDashboardAsync(
        Guid userId, int year, int month, CancellationToken cancellationToken)
    {
        if (!await db.Users.AnyAsync(user => user.Id == userId, cancellationToken))
            return null;

        var start = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = start.AddMonths(1);
        var monthTransactions = db.Transactions.AsNoTracking()
            .Where(transaction => transaction.UserId == userId
                && transaction.Date >= start
                && transaction.Date < end);

        var income = await monthTransactions
            .Where(transaction => transaction.Type == TransactionType.Income)
            .SumAsync(transaction => (decimal?)transaction.Amount, cancellationToken) ?? 0m;
        var expense = await monthTransactions
            .Where(transaction => transaction.Type == TransactionType.Expense)
            .SumAsync(transaction => (decimal?)transaction.Amount, cancellationToken) ?? 0m;
        var budgetLimit = await db.Budgets.AsNoTracking()
            .Where(budget => budget.UserId == userId
                && budget.Year == year
                && budget.Month == month)
            .SumAsync(budget => (decimal?)budget.LimitAmount, cancellationToken) ?? 0m;

        return new DevelopmentDashboardDto(
            year, month, income, expense, income - expense, budgetLimit);
    }
}
