using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Application.DTOs.Goals;

/// <summary>Fields used to create or replace a savings goal.</summary>
public sealed record GoalRequestDto
{
    [Required(ErrorMessage = "The name is required.")]
    [StringLength(150, ErrorMessage = "The name can have at most 150 characters.")]
    public string? Name { get; init; }

    [Required(ErrorMessage = "The target amount is required.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The target amount must be positive and within the allowed limit.")]
    public decimal? TargetAmount { get; init; }

    // Valor ja poupado. Opcional na criacao (0 por omissao).
    [Range(typeof(decimal), "0", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The saved amount cannot be negative and must be within the allowed limit.")]
    public decimal? CurrentAmount { get; init; }

    // Prazo opcional (so a data, sem horas).
    public DateOnly? Deadline { get; init; }

    // Conta onde o dinheiro da meta fica guardado (opcional).
    public Guid? AccountId { get; init; }
}

/// <summary>Amount and optional source account for a goal contribution.</summary>
public sealed record GoalContributionRequestDto
{
    public Guid? FromAccountId { get; init; }

    [Required(ErrorMessage = "The amount is required.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The amount must be positive and within the allowed limit.")]
    public decimal? Amount { get; init; }
}
