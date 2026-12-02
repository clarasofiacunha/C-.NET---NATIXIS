using Microsoft.AspNetCore.Identity;
using PersonalFinance.Application.Abstractions.Identity;

namespace PersonalFinance.Infrastructure.Identity;

public sealed class IdentityAuthenticator(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager) : IIdentityAuthenticator
{
    public async Task<IdentityPasswordSignInResult> PasswordSignInAsync(
        string email, string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
            return new IdentityPasswordSignInResult(false, null);

        var result = await signInManager.PasswordSignInAsync(
            user, password, isPersistent: false, lockoutOnFailure: true);
        return result.Succeeded
            ? new IdentityPasswordSignInResult(
                true, new IdentityUserInfo(user.Id, user.Name, user.Email))
            : new IdentityPasswordSignInResult(false, null);
    }

    public Task SignOutAsync() => signInManager.SignOutAsync();
}
