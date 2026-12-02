using PersonalFinance.Application.DTOs;
using PersonalFinance.Application.DTOs.Transactions;

namespace PersonalFinance.Application.Services;

public interface ITransactionService
{
    Task<PagedResponse<TransactionResponseDto>> GetAllAsync(Guid userId, TransactionQueryParameters query,
        CancellationToken cancellationToken);
    Task<TransactionResponseDto?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken);
    Task<TransactionOperationResult> CreateAsync(
        Guid userId, TransactionRequestDto request, CancellationToken cancellationToken);
    Task<TransactionOperationResult> UpdateAsync(
        Guid userId, Guid id, TransactionRequestDto request, CancellationToken cancellationToken);
    Task<TransactionDeleteStatus> DeleteAsync(
        Guid userId, Guid id, CancellationToken cancellationToken);
}

public enum TransactionOperationStatus
{
    Success,
    InvalidRequest,
    NotFound,
    Conflict
}

public sealed record TransactionOperationResult(
    TransactionOperationStatus Status,
    TransactionResponseDto? Transaction = null,
    string? Error = null);

public enum TransactionDeleteStatus
{
    Deleted,
    NotFound,
    Conflict
}