using Microsoft.AspNetCore.Identity;
using PersonalFinance.Application.Abstractions.Identity;

namespace PersonalFinance.Infrastructure.Identity;

public sealed class IdentityUserManager(
    UserManager<AppUser> userManager) : IIdentityUserManager
{
    public async Task<IdentityUserCreateResult> CreateAsync(
        Guid id, string name, string email, string password)
    {
        var user = new AppUser
        {
            Id = id,
            Name = name,
            UserName = email,
            Email = email,
            LockoutEnabled = true
        };

        var result = await userManager.CreateAsync(user, password);
        return new IdentityUserCreateResult(
            result.Succeeded,
            result.Errors
                .Select(error => new IdentityUserError(error.Code, error.Description))
                .ToArray());
    }

    public async Task<IdentityUserInfo?> FindByEmailAsync(string email)
    {
        var user = await userManager.FindByEmailAsync(email);
        return user is null ? null : ToInfo(user);
    }

    public async Task<IdentityUserInfo?> FindByIdAsync(Guid id)
    {
        var user = await userManager.FindByIdAsync(id.ToString());
        return user is null ? null : ToInfo(user);
    }

    public async Task<string?> GeneratePasswordResetTokenAsync(Guid id)
    {
        var user = await userManager.FindByIdAsync(id.ToString());
        return user is null
            ? null
            : await userManager.GeneratePasswordResetTokenAsync(user);
    }

    public async Task<IdentityUserOperationResult> ResetPasswordAsync(
        Guid id, string token, string newPassword)
    {
        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return new IdentityUserOperationResult(
                false,
                [new IdentityUserError("InvalidToken", "The recovery link is invalid or has expired.")]);
        }

        var result = await userManager.ResetPasswordAsync(user, token, newPassword);
        return new IdentityUserOperationResult(
            result.Succeeded,
            result.Errors
                .Select(error => new IdentityUserError(error.Code, error.Description))
                .ToArray());
    }

    private static IdentityUserInfo ToInfo(AppUser user) =>
        new(user.Id, user.Name, user.Email);
}
