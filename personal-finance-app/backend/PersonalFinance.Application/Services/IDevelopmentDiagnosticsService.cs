using PersonalFinance.Application.DTOs.Development;

namespace PersonalFinance.Application.Services;

public interface IDevelopmentDiagnosticsService
{
    Task<DevelopmentDatabaseCountsDto> GetDatabaseCountsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DevelopmentUserDto>> GetUsersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DevelopmentAccountDto>> GetAccountsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DevelopmentCategoryDto>> GetCategoriesAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DevelopmentTransactionDto>> GetTransactionsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DevelopmentBudgetDto>> GetBudgetsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<DevelopmentGoalDto>> GetGoalsAsync(Guid userId, CancellationToken cancellationToken);
    Task<DevelopmentDashboardDto?> GetDashboardAsync(
        Guid userId, int year, int month, CancellationToken cancellationToken);
}
