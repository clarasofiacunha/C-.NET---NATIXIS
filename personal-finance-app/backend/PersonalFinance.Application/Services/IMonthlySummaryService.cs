using PersonalFinance.Application.DTOs.Summary;

namespace PersonalFinance.Application.Services;

public interface IMonthlySummaryService
{
    Task<MonthlySummaryResponse> GetAsync(
        Guid userId, int year, int month, CancellationToken cancellationToken);
}
