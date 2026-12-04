using System.ComponentModel.DataAnnotations;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Transactions;

/// <summary>Fields used to create or replace a transaction.</summary>
public sealed record TransactionRequestDto
{
    [Required(ErrorMessage = "The account is required.")]
    public Guid? AccountId { get; init; }

    [Required(ErrorMessage = "The category is required.")]
    public Guid? CategoryId { get; init; }

    [Required(ErrorMessage = "The amount is required.")]
    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The amount must be positive and within the allowed limit.")]
    public decimal? Amount { get; init; }

    [Required(ErrorMessage = "The type is required.")]
    public TransactionType? Type { get; init; }

    // DateTimeOffset permite receber um instante com offset e gravar sempre em UTC.
    [Required(ErrorMessage = "The date is required.")]
    public DateTimeOffset? Date { get; init; }

    [StringLength(500, ErrorMessage = "The description cannot exceed 500 characters.")]
    public string? Description { get; init; }
}
