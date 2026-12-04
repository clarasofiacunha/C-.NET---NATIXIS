namespace PersonalFinance.Application.Abstractions.Diagnostics;

public interface IDatabaseHealthCheck
{
    Task<bool> IsDatabaseAvailableAsync(CancellationToken cancellationToken);
}
