using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Accounts;

/// <summary>Account details returned to its authenticated owner.</summary>
public sealed record AccountResponseDto(
    Guid Id,
    string Name,
    AccountType Type,
    decimal InitialBalance,
    decimal Balance,
    DateTime CreatedAt)
{
    public static AccountResponseDto FromModel(Account account) => new(
        account.Id,
        account.Name,
        account.Type,
        account.InitialBalance,
        account.Balance,
        account.CreatedAt);
}
