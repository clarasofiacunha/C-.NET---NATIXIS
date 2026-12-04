using PersonalFinance.Application.DTOs.Goals;

namespace PersonalFinance.Application.Services;

public interface IGoalService
{
    Task<List<GoalResponseDto>> GetAllAsync(Guid userId, CancellationToken cancellationToken);
    Task<GoalResponseDto?> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken);
    Task<GoalOperationResult<List<GoalContributionResponseDto>>> GetContributionsAsync(
        Guid userId, Guid id, CancellationToken cancellationToken);
    Task<GoalOperationResult<GoalContributionResponseDto>> UpdateContributionAsync(
        Guid userId,
        Guid id,
        Guid contributionId,
        UpdateGoalContributionRequestDto request,
        CancellationToken cancellationToken);
    Task<GoalDeleteResult> DeleteContributionAsync(
        Guid userId, Guid id, Guid contributionId, CancellationToken cancellationToken);
    Task<GoalOperationResult<GoalResponseDto>> CreateAsync(
        Guid userId, GoalRequestDto request, CancellationToken cancellationToken);
    Task<GoalOperationResult<GoalResponseDto>> UpdateAsync(
        Guid userId, Guid id, GoalRequestDto request, CancellationToken cancellationToken);
    Task<GoalOperationResult<GoalResponseDto>> AddContributionAsync(
        Guid userId, Guid id, GoalContributionRequestDto request, CancellationToken cancellationToken);
    Task<GoalDeleteResult> DeleteAsync(
        Guid userId, Guid id, CancellationToken cancellationToken);
}

public enum GoalOperationStatus
{
    Success,
    InvalidRequest,
    NotFound,
    Conflict
}

public sealed record GoalOperationResult<T>(
    GoalOperationStatus Status,
    T? Value = null,
    string? Error = null)
    where T : class;

public sealed record GoalDeleteResult(GoalOperationStatus Status, string? Error = null);
