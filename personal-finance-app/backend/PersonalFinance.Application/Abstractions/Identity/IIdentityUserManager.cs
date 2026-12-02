namespace PersonalFinance.Application.Abstractions.Identity;

public interface IIdentityUserManager
{
    Task<IdentityUserCreateResult> CreateAsync(
        Guid id, string name, string email, string password);
    Task<IdentityUserInfo?> FindByEmailAsync(string email);
    Task<IdentityUserInfo?> FindByIdAsync(Guid id);
    Task<string?> GeneratePasswordResetTokenAsync(Guid id);
    Task<IdentityUserOperationResult> ResetPasswordAsync(Guid id, string token, string newPassword);
}

public interface IIdentityAuthenticator
{
    Task<IdentityPasswordSignInResult> PasswordSignInAsync(string email, string password);
    Task SignOutAsync();
}

public sealed record IdentityUserInfo(Guid Id, string Name, string? Email);

public sealed record IdentityUserCreateResult(
    bool Succeeded,
    IReadOnlyList<IdentityUserError> Errors);

public sealed record IdentityPasswordSignInResult(bool Succeeded, IdentityUserInfo? User);

public sealed record IdentityUserOperationResult(
    bool Succeeded,
    IReadOnlyList<IdentityUserError> Errors);

public sealed record IdentityUserError(string Code, string Description);
