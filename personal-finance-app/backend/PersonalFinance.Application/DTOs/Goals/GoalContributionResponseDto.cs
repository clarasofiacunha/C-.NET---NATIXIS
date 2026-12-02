using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Goals;

/// <summary>One amount added to a savings goal.</summary>
public sealed record GoalContributionResponseDto(
    Guid Id,
    decimal Amount,
    DateTimeOffset Date,
    string? FromAccountName)
{
    public static GoalContributionResponseDto FromModel(GoalContribution contribution) => new(
        contribution.Id,
        contribution.Amount,
        new DateTimeOffset(DateTime.SpecifyKind(contribution.Date, DateTimeKind.Utc)),
        contribution.FromAccountName);
}
