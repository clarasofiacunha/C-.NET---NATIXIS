using PersonalFinance.Api.Models;

namespace PersonalFinance.Api.DTOs.Goals;

// Nao expoe a entidade EF nem dados de outros utilizadores.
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
