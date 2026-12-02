using PersonalFinance.Application.Abstractions.Identity;

namespace PersonalFinance.Application.Services;

public sealed class AuthService(
    IIdentityUserManager userManager,
    IIdentityAuthenticator authenticator,
    IPasswordRecoveryLinkBuilder recoveryLinkBuilder,
    IRecoveryEmailSender recoveryEmailSender) : IAuthService
{
    public async Task<IdentityUserInfo?> LoginAsync(string email, string password)
    {
        var result = await authenticator.PasswordSignInAsync(email.Trim(), password);
        return result.Succeeded ? result.User : null;
    }

    public Task<IdentityUserInfo?> GetUserAsync(Guid id) =>
        userManager.FindByIdAsync(id);

    public Task SignOutAsync() => authenticator.SignOutAsync();

    public async Task<PasswordRecoveryStatus> RequestPasswordResetAsync(
        string email, CancellationToken cancellationToken)
    {
        email = email.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
            return PasswordRecoveryStatus.AccountNotFound;

        try
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user.Id);
            if (token is null)
                return PasswordRecoveryStatus.AccountNotFound;

            var resetLink = recoveryLinkBuilder.Create(email, token);
            await recoveryEmailSender.SendPasswordResetAsync(email, resetLink, cancellationToken);
            return PasswordRecoveryStatus.Sent;
        }
        catch (RecoveryEmailDeliveryException)
        {
            return PasswordRecoveryStatus.DeliveryFailed;
        }
        catch (InvalidOperationException)
        {
            return PasswordRecoveryStatus.ConfigurationInvalid;
        }
    }

    public async Task<PasswordResetResult> ResetPasswordAsync(
        string email, string token, string newPassword)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null)
            return new(PasswordResetStatus.InvalidLink, []);

        var result = await userManager.ResetPasswordAsync(user.Id, token, newPassword);
        if (result.Succeeded)
            return new(PasswordResetStatus.Succeeded, []);

        if (result.Errors.Any(error => error.Code == "InvalidToken"))
            return new(PasswordResetStatus.InvalidLink, []);

        return new(PasswordResetStatus.ValidationFailed, result.Errors);
    }
}
