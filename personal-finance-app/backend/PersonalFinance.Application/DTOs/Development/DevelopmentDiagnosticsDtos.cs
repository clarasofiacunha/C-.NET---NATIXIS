using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Development;

public sealed record DevelopmentDatabaseCountsDto(
    int Users,
    int Accounts,
    int Categories,
    int Transactions,
    int Budgets,
    int Goals);

public sealed record DevelopmentUserDto(
    Guid Id,
    string Name,
    string? Email,
    DateTime CreatedAt);

public sealed record DevelopmentAccountDto(
    Guid Id,
    string Name,
    AccountType Type,
    decimal InitialBalance,
    decimal Balance,
    DateTime CreatedAt);

public sealed record DevelopmentCategoryDto(
    Guid Id,
    string Name,
    TransactionType Type);

public sealed record DevelopmentTransactionDto(
    Guid Id,
    DateTime Date,
    TransactionType Type,
    decimal Amount,
    string? Description,
    Guid AccountId,
    string Account,
    Guid CategoryId,
    string Category);

public sealed record DevelopmentBudgetDto(
    Guid Id,
    int Year,
    int Month,
    decimal LimitAmount,
    Guid CategoryId,
    string Category);

public sealed record DevelopmentGoalDto(
    Guid Id,
    string Name,
    decimal TargetAmount,
    decimal CurrentAmount,
    DateTime? Deadline);

public sealed record DevelopmentDashboardDto(
    int Year,
    int Month,
    decimal Income,
    decimal Expense,
    decimal BalanceForMonth,
    decimal TotalBudgetLimit);
