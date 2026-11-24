using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Api.DTOs.Goals;

// O mesmo contrato e usado na criacao (POST) e na edicao completa (PUT).
public sealed class GoalRequestDto
{
    [Required(ErrorMessage = "The name is required.")]
    [StringLength(150, ErrorMessage = "The name can have at most 150 characters.")]
    public string? Name { get; set; }

    [Required(ErrorMessage = "The target amount is required.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The target amount must be positive and within the allowed limit.")]
    public decimal? TargetAmount { get; set; }

    // Valor ja poupado. Opcional na criacao (0 por omissao).
    [Range(typeof(decimal), "0", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The saved amount cannot be negative and must be within the allowed limit.")]
    public decimal? CurrentAmount { get; set; }

    // Prazo opcional (so a data, sem horas).
    public DateOnly? Deadline { get; set; }

    // Conta onde o dinheiro da meta fica guardado (opcional).
    public Guid? AccountId { get; set; }
}

// Valor a juntar a uma meta ("Add money").
// Se FromAccountId for outra conta que nao a da meta, o dinheiro e transferido para a conta da meta.
public sealed class GoalContributionRequestDto
{
    public Guid? FromAccountId { get; set; }

    [Required(ErrorMessage = "The amount is required.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The amount must be positive and within the allowed limit.")]
    public decimal? Amount { get; set; }
}
