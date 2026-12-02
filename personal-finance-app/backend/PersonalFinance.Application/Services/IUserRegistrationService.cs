using PersonalFinance.Application.DTOs.Auth;

namespace PersonalFinance.Application.Services;

public interface IUserRegistrationService
{
    Task<UserRegistrationResult> RegisterAsync(
        RegisterRequestDto request, CancellationToken cancellationToken);
}

public sealed record UserRegistrationResult(
    RegisteredUser? User,
    IReadOnlyList<RegistrationError> Errors)
{
    public bool Succeeded => User is not null;
}

public sealed record RegisteredUser(Guid Id, string Name, string? Email);
public sealed record RegistrationError(string Code, string Description);
