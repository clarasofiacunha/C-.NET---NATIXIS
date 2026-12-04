namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Identity details for the current authenticated user.</summary>
public sealed record MeResponseDto(Guid Id, string Name, string? Email);