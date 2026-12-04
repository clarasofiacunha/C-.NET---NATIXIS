namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Authenticated user details returned after sign-in.</summary>
public sealed record LoginResponseDto(Guid Id, string Name, string? Email);