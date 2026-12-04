using PersonalFinance.Application.Abstractions.Identity;
using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.DTOs.Auth;
using PersonalFinance.Domain.Categories;
using PersonalFinance.Domain.Models;

namespace PersonalFinance.Application.Services;

public sealed class UserRegistrationService(
    IIdentityUserManager userManager,
    IApplicationDbContext db) : IUserRegistrationService
{
    public async Task<UserRegistrationResult> RegisterAsync(
        RegisterRequestDto request, CancellationToken cancellationToken)
    {
        var email = request.Email!.Trim();
        var id = Guid.NewGuid();
        var name = request.Name!.Trim();

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        var result = await userManager.CreateAsync(id, name, email, request.Password!);
        if (!result.Succeeded)
        {
            return new UserRegistrationResult(
                null,
                result.Errors.Select(error => new RegistrationError(error.Code, error.Description)).ToArray());
        }

        db.AddRange(DefaultCategoryPresets.CreateForUser(id));
        db.AddRange(DefaultCategoryPresets.CreateIncomeForUser(id));
        await db.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return new UserRegistrationResult(new RegisteredUser(id, name, email), []);
    }
}
