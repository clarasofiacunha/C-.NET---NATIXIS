using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Application.DTOs.Goals;

/// <summary>Fields that can be corrected on a recorded goal contribution.</summary>
public sealed record UpdateGoalContributionRequestDto
{
    [Required]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true)]
    public decimal? Amount { get; init; }

    [Required]
    public DateOnly? Date { get; init; }
}
