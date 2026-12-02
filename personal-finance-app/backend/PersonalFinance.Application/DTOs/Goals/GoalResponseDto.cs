using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Goals;

/// <summary>Savings goal details returned to its authenticated owner.</summary>
public sealed record GoalResponseDto(
    Guid Id,
    string Name,
    decimal TargetAmount,
    decimal CurrentAmount,
    DateOnly? Deadline,
    Guid? AccountId,
    string? AccountName)
{
    public static GoalResponseDto FromModel(Goal goal, string? accountName) => new(
        goal.Id,
        goal.Name,
        goal.TargetAmount,
        goal.CurrentAmount,
        goal.Deadline.HasValue ? DateOnly.FromDateTime(goal.Deadline.Value) : null,
        goal.AccountId,
        goal.AccountId.HasValue ? accountName : null);
}
