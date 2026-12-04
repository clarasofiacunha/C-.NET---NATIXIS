using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Transactions;

/// <summary>Transaction details returned to its authenticated owner.</summary>
public sealed record TransactionResponseDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    Guid CategoryId,
    string CategoryName,
    decimal Amount,
    TransactionType Type,
    DateTime Date,
    string? Description);
