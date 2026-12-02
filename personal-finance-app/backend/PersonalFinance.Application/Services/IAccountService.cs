using PersonalFinance.Application.DTOs.Accounts;

namespace PersonalFinance.Application.Services;

public interface IAccountService
{
    Task<List<AccountResponseDto>> GetAllAsync(Guid userId, CancellationToken cancellationToken);
    Task<AccountResponseDto?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken);
    Task<AccountOperationResult> CreateAsync(Guid userId, AccountRequestDto request, CancellationToken cancellationToken);
    Task<AccountOperationResult> UpdateAsync(Guid userId, Guid id, AccountRequestDto request, CancellationToken cancellationToken);
    Task<AccountDeleteResult> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}

public enum AccountOperationStatus
{
    Success,
    InvalidRequest,
    NotFound,
    Conflict
}

public sealed record AccountOperationResult(
    AccountOperationStatus Status,
    AccountResponseDto? Account = null,
    string? Error = null);

public enum AccountDeleteResult
{
    Deleted,
    NotFound,
    HasTransactions,
    HasTransfers,
    HasRelatedRecords
}