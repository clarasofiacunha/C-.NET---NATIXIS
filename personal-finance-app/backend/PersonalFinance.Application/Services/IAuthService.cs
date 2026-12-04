using PersonalFinance.Application.Abstractions.Identity;

namespace PersonalFinance.Application.Services;

public interface IAuthService
{
    Task<IdentityUserInfo?> LoginAsync(string email, string password);
    Task<IdentityUserInfo?> GetUserAsync(Guid id);
    Task SignOutAsync();
    Task<PasswordRecoveryStatus> RequestPasswordResetAsync(
        string email, CancellationToken cancellationToken);
    Task<PasswordResetResult> ResetPasswordAsync(
        string email, string token, string newPassword);
}

public enum PasswordRecoveryStatus
{
    Sent,
    AccountNotFound,
    DeliveryFailed,
    ConfigurationInvalid
}

public enum PasswordResetStatus
{
    Succeeded,
    InvalidLink,
    ValidationFailed
}

public sealed record PasswordResetResult(
    PasswordResetStatus Status,
    IReadOnlyList<IdentityUserError> Errors);

public interface IPasswordRecoveryLinkBuilder
{
    Uri Create(string email, string token);
}
