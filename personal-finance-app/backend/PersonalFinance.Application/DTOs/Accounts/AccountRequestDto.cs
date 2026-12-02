using System.ComponentModel.DataAnnotations;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Accounts;

/// <summary>Fields used to create or replace an account.</summary>
public sealed record AccountRequestDto
{
    [Required(ErrorMessage = "The name is required.")]
    [StringLength(120, ErrorMessage = "The name can have at most 120 characters.")]
    public string? Name { get; init; }

    [Required(ErrorMessage = "The account type is required.")]
    public AccountType? Type { get; init; }

    [Required(ErrorMessage = "The initial balance is required.")]
    [Range(typeof(decimal), "-9999999999999999.99", "9999999999999999.99",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "The initial balance is outside the allowed range.")]
    public decimal? InitialBalance { get; init; }
}
