using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using PersonalFinance.Application.DTOs.Auth;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Route("auth")]
public class AuthController(
    IAuthService authService,
    IUserRegistrationService userRegistrationService,
    ILogger<AuthController> logger) : ControllerBase
{
    private const string PasswordRecoveryMessage =
        "If an account exists for this email, you will receive instructions to reset your password.";

    [HttpPost("register")]
    [ProducesResponseType(typeof(RegisterResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(
        RegisterRequestDto request, CancellationToken cancellationToken)
    {
        var result = await userRegistrationService.RegisterAsync(request, cancellationToken);
        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                errors = result.Errors
                    .GroupBy(error => error.Code)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray())
            });
        }

        var user = result.User
            ?? throw new InvalidOperationException("A successful registration must return a user.");

        return StatusCode(
            StatusCodes.Status201Created,
            new RegisterResponseDto(user.Id, user.Name, user.Email));
    }

    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequestDto request)
    {
        var user = await authService.LoginAsync(request.Email!, request.Password!);
        if (user is null)
            return Unauthorized(new { error = "Invalid email or password." });

        return Ok(new LoginResponseDto(user.Id, user.Name, user.Email));
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("password-recovery")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var status = await authService.RequestPasswordResetAsync(
            request.Email!, cancellationToken);
        if (status == PasswordRecoveryStatus.DeliveryFailed)
        {
            logger.LogWarning("Could not deliver a password recovery email.");
        }
        else if (status == PasswordRecoveryStatus.ConfigurationInvalid)
        {
            logger.LogError("Password recovery email configuration is invalid.");
        }

        return Ok(new { message = PasswordRecoveryMessage });
    }

    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequestDto request)
    {
        var result = await authService.ResetPasswordAsync(
            request.Email!, request.Token!, request.NewPassword!);
        if (result.Status == PasswordResetStatus.Succeeded)
            return NoContent();
        if (result.Status == PasswordResetStatus.InvalidLink)
            return BadRequest(new { error = "The recovery link is invalid or has expired." });

        return BadRequest(new
        {
            errors = result.Errors
                .GroupBy(error => error.Code)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray())
        });
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(MeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Me()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
            return Unauthorized();

        var user = await authService.GetUserAsync(userId);
        if (user is null)
            return Unauthorized();

        return Ok(new MeResponseDto(user.Id, user.Name, user.Email));
    }

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout()
    {
        await authService.SignOutAsync();
        return NoContent();
    }
}
