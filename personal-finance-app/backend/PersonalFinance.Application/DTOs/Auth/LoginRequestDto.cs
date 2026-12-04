using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Credentials submitted to sign in.</summary>
public sealed record LoginRequestDto(
	[param: Required, EmailAddress, StringLength(256)] string? Email,
	[param: Required] string? Password);
