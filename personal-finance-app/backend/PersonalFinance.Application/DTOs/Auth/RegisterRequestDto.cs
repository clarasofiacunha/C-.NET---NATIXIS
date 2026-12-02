using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Fields required to register a user.</summary>
public sealed record RegisterRequestDto(
	[param: Required, StringLength(150, MinimumLength = 2)] string? Name,
	[param: Required, EmailAddress, StringLength(256)] string? Email,
	[param: Required, StringLength(100, MinimumLength = 8)] string? Password);
