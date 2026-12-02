using Microsoft.EntityFrameworkCore;
using Npgsql;
using PersonalFinance.Api.Data;
using PersonalFinance.Api.DTOs.Transactions;
using PersonalFinance.Api.Models;
using PersonalFinance.Api.Services;
using Testcontainers.PostgreSql;

namespace PersonalFinance.Tests;

public sealed class PostgreSqlIntegrationTests(PostgreSqlFixture fixture)
    : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task CreateExpense_PersistsTransactionAndUpdatedBalance()
    {
        var user = NewUser();
        var account = new Account
        {
            UserId = user.Id,
            Name = "Checking",
            Type = AccountType.Checking,
            InitialBalance = 100m,
            Balance = 100m
        };
        var category = new Category
        {
            UserId = user.Id,
            Name = "Food",
            Type = TransactionType.Expense
        };

        await using (var db = fixture.CreateDbContext())
        {
            db.Users.Add(user);
            db.Accounts.Add(account);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            var service = new TransactionService(db);
            var result = await service.CreateAsync(user.Id, new TransactionRequestDto
            {
                AccountId = account.Id,
                CategoryId = category.Id,
                Amount = 25m,
                Type = TransactionType.Expense,
                Date = DateTimeOffset.UtcNow
            }, CancellationToken.None);

            Assert.Equal(TransactionOperationStatus.Success, result.Status);
        }

        await using var verificationDb = fixture.CreateDbContext();
        var savedAccount = await verificationDb.Accounts.SingleAsync(item => item.Id == account.Id);
        Assert.Equal(75m, savedAccount.Balance);
        Assert.Equal(1, await verificationDb.Transactions.CountAsync(
            item => item.UserId == user.Id && item.AccountId == account.Id));
    }

    [Fact]
    public async Task TransactionCannotReferenceAnotherUsersAccount()
    {
        var owner = NewUser();
        var otherUser = NewUser();
        var otherAccount = new Account
        {
            UserId = otherUser.Id,
            Name = "Other user's account",
            Type = AccountType.Checking
        };
        var category = new Category
        {
            UserId = owner.Id,
            Name = "Food",
            Type = TransactionType.Expense
        };

        await using var db = fixture.CreateDbContext();
        db.Users.AddRange(owner, otherUser);
        db.Accounts.Add(otherAccount);
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        db.Transactions.Add(new FinanceTransaction
        {
            UserId = owner.Id,
            AccountId = otherAccount.Id,
            CategoryId = category.Id,
            Amount = 25m,
            Type = TransactionType.Expense
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => db.SaveChangesAsync());

        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgresException.SqlState);
    }

    private static AppUser NewUser()
    {
        var id = Guid.NewGuid();
        return new AppUser
        {
            Id = id,
            UserName = $"user-{id:N}@example.test",
            Email = $"user-{id:N}@example.test",
            Name = "Integration test user"
        };
    }
}

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container =
        new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync()
    {
        await container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await container.DisposeAsync();
    }

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(container.GetConnectionString())
            .Options;
        return new AppDbContext(options);
    }
}
