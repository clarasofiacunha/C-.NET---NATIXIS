using System.ComponentModel.DataAnnotations;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Categories;

/// <summary>Fields used to create or replace a category.</summary>
public sealed record CategoryRequestDto
{
    [Required(ErrorMessage = "The category name is required.")]
    [StringLength(100, ErrorMessage = "The name can have at most 100 characters.")]
    public string? Name { get; init; }

    [Required(ErrorMessage = "The category type is required.")]
    public TransactionType? Type { get; init; }

    [StringLength(32, ErrorMessage = "The icon can have at most 32 characters.")]
    public string? Icon { get; init; }
}
