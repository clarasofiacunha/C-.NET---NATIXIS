using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PersonalFinance.Infrastructure.Persistence;

namespace PersonalFinance.Tests;

internal static class TestServiceCollectionExtensions
{
    public static void ReplaceAppDbContextWithInMemory(
        this IServiceCollection services, string databaseName)
    {
        services.RemoveAll<AppDbContext>();
        services.RemoveAll<DbContextOptions<AppDbContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
        services.AddDbContext<AppDbContext>(
            options => options.UseInMemoryDatabase(databaseName));
    }
}
