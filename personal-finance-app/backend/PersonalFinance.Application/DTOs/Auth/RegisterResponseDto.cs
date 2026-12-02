namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Newly registered user details.</summary>
public sealed record RegisterResponseDto(Guid Id, string Name, string? Email);