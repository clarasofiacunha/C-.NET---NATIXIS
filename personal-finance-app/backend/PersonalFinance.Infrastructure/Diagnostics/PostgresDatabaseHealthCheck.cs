using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using PersonalFinance.Application.Abstractions.Diagnostics;
using PersonalFinance.Infrastructure.Persistence;

namespace PersonalFinance.Infrastructure.Diagnostics;

public sealed class PostgresDatabaseHealthCheck(
    AppDbContext db,
    ILogger<PostgresDatabaseHealthCheck> logger) : IDatabaseHealthCheck
{
    public async Task<bool> IsDatabaseAvailableAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken);
        }
        catch (NpgsqlException exception)
        {
            logger.LogWarning(exception, "Health check could not connect to PostgreSQL.");
            return false;
        }
    }
}
