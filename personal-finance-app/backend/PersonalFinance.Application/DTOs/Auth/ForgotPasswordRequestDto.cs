using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Payload requesting password-reset instructions.</summary>
public sealed record ForgotPasswordRequestDto(
    [param: Required, EmailAddress, StringLength(256)] string? Email);
