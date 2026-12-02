using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PersonalFinance.Infrastructure.Persistence;
using PersonalFinance.Infrastructure.Identity;
using PersonalFinance.Application.Abstractions.Identity;
using PersonalFinance.Application.Abstractions.Persistence;
using PersonalFinance.Application.DTOs.Auth;
using PersonalFinance.Application.DTOs.Goals;
using PersonalFinance.Application.DTOs.Transactions;
using PersonalFinance.Domain.Models;
using PersonalFinance.Application.Services;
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

    [Fact]
    public async Task TransactionUpdateAndDelete_KeepBothAccountBalancesConsistent()
    {
        var user = NewUser();
        var checking = NewAccount(user.Id, "Checking", 100m);
        var savings = NewAccount(user.Id, "Savings", 40m);
        var category = new Category
        {
            UserId = user.Id,
            Name = "Food",
            Type = TransactionType.Expense
        };

        await using var db = fixture.CreateDbContext();
        db.Users.Add(user);
        db.Accounts.AddRange(checking, savings);
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var service = new TransactionService(db);
        var created = await service.CreateAsync(user.Id, new TransactionRequestDto
        {
            AccountId = checking.Id,
            CategoryId = category.Id,
            Amount = 25m,
            Type = TransactionType.Expense,
            Date = DateTimeOffset.UtcNow
        }, CancellationToken.None);
        Assert.Equal(TransactionOperationStatus.Success, created.Status);
        Assert.Equal(75m, checking.Balance);

        var updated = await service.UpdateAsync(user.Id, created.Transaction!.Id,
            new TransactionRequestDto
            {
                AccountId = savings.Id,
                CategoryId = category.Id,
                Amount = 50m,
                Type = TransactionType.Income,
                Date = DateTimeOffset.UtcNow
            }, CancellationToken.None);

        Assert.Equal(TransactionOperationStatus.Success, updated.Status);
        Assert.Equal(100m, checking.Balance);
        Assert.Equal(90m, savings.Balance);

        var deleted = await service.DeleteAsync(
            user.Id, created.Transaction.Id, CancellationToken.None);

        Assert.Equal(TransactionDeleteStatus.Deleted, deleted);
        Assert.Equal(100m, checking.Balance);
        Assert.Equal(40m, savings.Balance);
        Assert.Empty(await db.Transactions
            .Where(item => item.UserId == user.Id)
            .ToListAsync());
    }

    [Fact]
    public async Task CategoryAndBudgetUniqueIndexes_AreEnforcedByPostgreSql()
    {
        var user = NewUser();
        var category = new Category
        {
            UserId = user.Id,
            Name = "Food",
            Type = TransactionType.Expense
        };

        await using (var db = fixture.CreateDbContext())
        {
            db.Users.Add(user);
            db.Categories.Add(category);
            await db.SaveChangesAsync();
        }

        await using (var duplicateCategoryDb = fixture.CreateDbContext())
        {
            duplicateCategoryDb.Categories.Add(new Category
            {
                UserId = user.Id,
                Name = category.Name,
                Type = category.Type
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(
                () => duplicateCategoryDb.SaveChangesAsync());
            var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
            Assert.Equal(PostgresErrorCodes.UniqueViolation, postgresException.SqlState);
            Assert.Equal("IX_Categories_UserId_Name_Type", postgresException.ConstraintName);
        }

        var budget = new Budget
        {
            UserId = user.Id,
            CategoryId = category.Id,
            Year = 2026,
            Month = 12,
            LimitAmount = 100m
        };

        await using (var budgetDb = fixture.CreateDbContext())
        {
            budgetDb.Budgets.Add(budget);
            await budgetDb.SaveChangesAsync();
        }

        await using var duplicateBudgetDb = fixture.CreateDbContext();
        duplicateBudgetDb.Budgets.Add(new Budget
        {
            UserId = user.Id,
            CategoryId = category.Id,
            Year = budget.Year,
            Month = budget.Month,
            LimitAmount = 200m
        });

        var budgetException = await Assert.ThrowsAsync<DbUpdateException>(
            () => duplicateBudgetDb.SaveChangesAsync());
        var budgetPostgresException = Assert.IsType<PostgresException>(budgetException.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, budgetPostgresException.SqlState);
        Assert.Equal(
            "IX_Budgets_UserId_CategoryId_Year_Month",
            budgetPostgresException.ConstraintName);
    }

    [Fact]
    public async Task GoalContributionLifecycle_PersistsLinkedTransferAndReversesBalances()
    {
        var user = NewUser();
        var checking = NewAccount(user.Id, "Checking", 500m);
        var savings = NewAccount(user.Id, "Savings", 100m);
        var goal = new Goal
        {
            UserId = user.Id,
            Name = "Holiday",
            TargetAmount = 1000m,
            AccountId = savings.Id
        };

        await using var db = fixture.CreateDbContext();
        db.Users.Add(user);
        db.Accounts.AddRange(checking, savings);
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var service = new GoalService(db);
        var added = await service.AddContributionAsync(
            user.Id,
            goal.Id,
            new GoalContributionRequestDto
            {
                Amount = 75m,
                FromAccountId = checking.Id
            },
            CancellationToken.None);

        Assert.Equal(GoalOperationStatus.Success, added.Status);
        var contribution = await db.GoalContributions.SingleAsync(
            item => item.UserId == user.Id && item.GoalId == goal.Id);
        var transfer = await db.Transfers.SingleAsync(
            item => item.UserId == user.Id && item.GoalId == goal.Id);
        Assert.Equal(425m, checking.Balance);
        Assert.Equal(175m, savings.Balance);
        Assert.Equal(75m, (await db.Goals.SingleAsync(item => item.Id == goal.Id)).CurrentAmount);
        Assert.Equal(transfer.Id, contribution.TransferId);

        var updated = await service.UpdateContributionAsync(
            user.Id,
            goal.Id,
            contribution.Id,
            new UpdateGoalContributionRequestDto
            {
                Amount = 50m,
                Date = new DateOnly(2026, 12, 1)
            },
            CancellationToken.None);

        Assert.Equal(GoalOperationStatus.Success, updated.Status);
        Assert.Equal(450m, checking.Balance);
        Assert.Equal(150m, savings.Balance);
        Assert.Equal(50m, (await db.Transfers.SingleAsync(
            item => item.UserId == user.Id && item.GoalId == goal.Id)).Amount);

        var deleted = await service.DeleteContributionAsync(
            user.Id, goal.Id, contribution.Id, CancellationToken.None);

        Assert.Equal(GoalOperationStatus.Success, deleted.Status);
        Assert.Equal(500m, checking.Balance);
        Assert.Equal(100m, savings.Balance);
        Assert.Equal(0m, (await db.Goals.SingleAsync(item => item.Id == goal.Id)).CurrentAmount);
        Assert.Empty(await db.GoalContributions
            .Where(item => item.UserId == user.Id && item.GoalId == goal.Id)
            .ToListAsync());
        Assert.Empty(await db.Transfers
            .Where(item => item.UserId == user.Id && item.GoalId == goal.Id)
            .ToListAsync());
    }

    [Fact]
    public async Task Registration_PersistsUserAndDefaultCategories()
    {
        await using var provider = CreateRegistrationServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var registration = scope.ServiceProvider.GetRequiredService<IUserRegistrationService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = $"user-{Guid.NewGuid():N}@example.test";

        var result = await registration.RegisterAsync(new RegisterRequestDto(
            "Registration integration test", email, "Password1!"), CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Equal(10, await db.Categories.CountAsync(category =>
            category.UserId == result.User.Id));
    }

    [Fact]
    public async Task Registration_RollsBackUserWhenDefaultCategorySaveFails()
    {
        await using var provider = CreateRegistrationServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var registration = scope.ServiceProvider.GetRequiredService<IUserRegistrationService>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = $"user-{Guid.NewGuid():N}@example.test";

        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE FUNCTION reject_test_category_insert() RETURNS trigger AS $$
            BEGIN
                RAISE EXCEPTION 'Test category insert failure';
            END;
            $$ LANGUAGE plpgsql;
            CREATE TRIGGER reject_test_category_insert
                BEFORE INSERT ON "Categories"
                FOR EACH ROW EXECUTE FUNCTION reject_test_category_insert();
            """);

        try
        {
            await Assert.ThrowsAsync<PersistenceException>(() =>
                registration.RegisterAsync(
                    new RegisterRequestDto("Registration rollback test", email, "Password1!"),
                    CancellationToken.None));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync(
                """
                DROP TRIGGER reject_test_category_insert ON "Categories";
                DROP FUNCTION reject_test_category_insert();
                """);
        }

        Assert.False(await db.Users.AnyAsync(user => user.Email == email));
    }

    [Fact]
    public async Task ConcurrentGoalUpdates_ReturnConflictInsteadOfOverwriting()
    {
        var user = NewUser();
        var goal = new Goal
        {
            UserId = user.Id,
            Name = "Holiday",
            TargetAmount = 1000m
        };

        await using (var setupDb = fixture.CreateDbContext())
        {
            setupDb.Users.Add(user);
            setupDb.Goals.Add(goal);
            await setupDb.SaveChangesAsync();
        }

        await using var firstDb = fixture.CreateDbContext();
        await using var staleDb = fixture.CreateDbContext();
        await firstDb.Goals.SingleAsync(item => item.Id == goal.Id);
        await staleDb.Goals.SingleAsync(item => item.Id == goal.Id);

        var firstUpdate = await new GoalService(firstDb).UpdateAsync(
            user.Id, goal.Id,
            new GoalRequestDto { Name = "First update", TargetAmount = 1200m },
            CancellationToken.None);
        var staleUpdate = await new GoalService(staleDb).UpdateAsync(
            user.Id, goal.Id,
            new GoalRequestDto { Name = "Stale update", TargetAmount = 1500m },
            CancellationToken.None);

        Assert.Equal(GoalOperationStatus.Success, firstUpdate.Status);
        Assert.Equal(GoalOperationStatus.Conflict, staleUpdate.Status);

        await using var verificationDb = fixture.CreateDbContext();
        var savedGoal = await verificationDb.Goals.SingleAsync(item => item.Id == goal.Id);
        Assert.Equal("First update", savedGoal.Name);
        Assert.Equal(1200m, savedGoal.TargetAmount);
    }

    private static Account NewAccount(Guid userId, string name, decimal balance) => new()
    {
        UserId = userId,
        Name = name,
        Type = AccountType.Checking,
        InitialBalance = balance,
        Balance = balance
    };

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

    private ServiceProvider CreateRegistrationServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(fixture.ConnectionString));
        services.AddScoped<IApplicationDbContext>(provider =>
            provider.GetRequiredService<AppDbContext>());
        services.AddIdentityCore<AppUser>()
            .AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<IIdentityUserManager, IdentityUserManager>();
        services.AddScoped<IUserRegistrationService, UserRegistrationService>();
        return services.BuildServiceProvider();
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

    public string ConnectionString => container.GetConnectionString();

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new AppDbContext(options);
    }
}
