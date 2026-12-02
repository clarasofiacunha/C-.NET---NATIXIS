using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.DTOs.Categories;

/// <summary>Categoria pertencente ao utilizador autenticado.</summary>
public sealed record CategoryResponseDto(Guid Id, string Name, TransactionType Type, string Icon);
