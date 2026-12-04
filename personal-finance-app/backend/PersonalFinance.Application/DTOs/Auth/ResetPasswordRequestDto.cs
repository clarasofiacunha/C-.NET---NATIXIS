using System.ComponentModel.DataAnnotations;

namespace PersonalFinance.Application.DTOs.Auth;

/// <summary>Payload that validates a reset token and sets a new password.</summary>
public sealed record ResetPasswordRequestDto(
    [param: Required, EmailAddress, StringLength(256)] string? Email,
    [param: Required] string? Token,
    [param: Required, StringLength(100)] string? NewPassword);
