namespace PersonalFinance.Application.DTOs;

/// <summary>Generic envelope for paged API results.</summary>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
