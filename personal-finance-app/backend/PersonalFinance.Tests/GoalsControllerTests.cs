using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalFinance.Api.Controllers;
using PersonalFinance.Api.Data;
using PersonalFinance.Api.DTOs.Goals;
using PersonalFinance.Api.Models;

namespace PersonalFinance.Tests;

// Testes ao GoalsController, sem PostgreSQL. A autenticacao e simulada via ClaimsPrincipal.
public sealed class GoalsControllerTests
{
    private static AppDbContext NewDatabase()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"goals-test-{Guid.NewGuid():N}")
            .Options;
        return new AppDbContext(options);
    }

    private static GoalsController NewController(AppDbContext db, Guid? userId)
    {
        var claims = userId.HasValue
            ? new[] { new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()) }
            : Array.Empty<Claim>();
        return new GoalsController(db)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims,
                        userId.HasValue ? "TestAuth" : null))
                }
            }
        };
    }

    private static Goal NewGoal(Guid userId, string name, decimal target = 1000m,
        decimal current = 0m, DateTime? deadline = null) => new()
    {
        UserId = userId,
        Name = name,
        TargetAmount = target,
        CurrentAmount = current,
        Deadline = deadline
    };

    private static GoalRequestDto Request(string? name = "Holiday", decimal? target = 1200m,
        decimal? current = 100m, DateOnly? deadline = null) => new()
    {
        Name = name,
        TargetAmount = target,
        CurrentAmount = current,
        Deadline = deadline
    };

    [Fact]
    public async Task Create_ValidRequest_Returns201AndPersistsTrimmedGoal()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();

        var result = await NewController(db, userId).Create(
            Request("  Holiday  ", deadline: new DateOnly(2027, 7, 1)), CancellationToken.None);

        var created = Assert.IsType<CreatedAtActionResult>(result.Result);
        var dto = Assert.IsType<GoalResponseDto>(created.Value);
        Assert.Equal("Holiday", dto.Name);
        Assert.Equal(new DateOnly(2027, 7, 1), dto.Deadline);
        var saved = await db.Goals.SingleAsync();
        Assert.Equal(userId, saved.UserId);
        Assert.Equal(100m, saved.CurrentAmount);
        Assert.Equal(DateTimeKind.Utc, saved.Deadline!.Value.Kind);
    }

    [Fact]
    public async Task Create_WithoutCurrentAmount_StartsAtZero()
    {
        await using var db = NewDatabase();

        await NewController(db, Guid.NewGuid()).Create(Request(current: null), CancellationToken.None);

        Assert.Equal(0m, (await db.Goals.SingleAsync()).CurrentAmount);
    }

    [Theory]
    [InlineData("   ", 100.0, 0.0)]
    [InlineData("Holiday", 0.0, 0.0)]
    [InlineData("Holiday", -5.0, 0.0)]
    [InlineData("Holiday", 10.005, 0.0)]
    [InlineData("Holiday", 100.0, -1.0)]
    public async Task Create_InvalidRequest_Returns400(string name, double target, double current)
    {
        await using var db = NewDatabase();

        var result = await NewController(db, Guid.NewGuid()).Create(
            Request(name, (decimal)target, (decimal)current), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Empty(db.Goals);
    }

    [Fact]
    public async Task GetAll_ReturnsOnlyOwnGoals_NearestDeadlineFirstAndNoDeadlineLast()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        db.Goals.AddRange(
            NewGoal(userId, "No deadline"),
            NewGoal(userId, "Later", deadline: new DateTime(2028, 1, 1, 12, 0, 0, DateTimeKind.Utc)),
            NewGoal(userId, "Sooner", deadline: new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc)),
            NewGoal(Guid.NewGuid(), "Someone else's"));
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).GetAll(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var goals = Assert.IsType<List<GoalResponseDto>>(ok.Value);
        Assert.Equal(new[] { "Sooner", "Later", "No deadline" }, goals.Select(g => g.Name));
    }

    [Fact]
    public async Task Update_ReplacesFieldsAndCanClearDeadline()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var goal = NewGoal(userId, "Old", deadline: new DateTime(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc));
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).Update(
            goal.Id, Request("New car", 8000m, 2500m, deadline: null), CancellationToken.None);

        var dto = Assert.IsType<GoalResponseDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal("New car", dto.Name);
        Assert.Equal(8000m, dto.TargetAmount);
        Assert.Equal(2500m, dto.CurrentAmount);
        Assert.Null(dto.Deadline);
    }

    [Fact]
    public async Task AddContribution_IncreasesSavedAmountAndCanExceedTarget()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var goal = NewGoal(userId, "Holiday", target: 100m, current: 90m);
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).AddContribution(
            goal.Id, new GoalContributionRequestDto { Amount = 25.50m }, CancellationToken.None);

        var dto = Assert.IsType<GoalResponseDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(115.50m, dto.CurrentAmount);
        Assert.Equal(115.50m, (await db.Goals.SingleAsync()).CurrentAmount);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-10.0)]
    [InlineData(1.001)]
    public async Task AddContribution_InvalidAmount_Returns400(double amount)
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var goal = NewGoal(userId, "Holiday", current: 50m);
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).AddContribution(
            goal.Id, new GoalContributionRequestDto { Amount = (decimal)amount }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(50m, (await db.Goals.SingleAsync()).CurrentAmount);
    }

    [Fact]
    public async Task AnotherUsersGoal_IsNotFoundForReadUpdateContributeAndDelete()
    {
        await using var db = NewDatabase();
        var goal = NewGoal(Guid.NewGuid(), "Private", current: 10m);
        db.Goals.Add(goal);
        await db.SaveChangesAsync();
        var intruder = NewController(db, Guid.NewGuid());

        Assert.IsType<NotFoundResult>((await intruder.GetById(goal.Id, CancellationToken.None)).Result);
        Assert.IsType<NotFoundResult>((await intruder.Update(goal.Id, Request(), CancellationToken.None)).Result);
        Assert.IsType<NotFoundResult>((await intruder.AddContribution(
            goal.Id, new GoalContributionRequestDto { Amount = 5m }, CancellationToken.None)).Result);
        Assert.IsType<NotFoundResult>(await intruder.Delete(goal.Id, CancellationToken.None));

        var saved = await db.Goals.SingleAsync();
        Assert.Equal("Private", saved.Name);
        Assert.Equal(10m, saved.CurrentAmount);
    }

    [Fact]
    public async Task Delete_OwnGoal_Returns204AndRemovesIt()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var goal = NewGoal(userId, "Holiday");
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).Delete(goal.Id, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Empty(db.Goals);
    }

    [Fact]
    public async Task GetAll_WithoutUserClaim_Returns401()
    {
        await using var db = NewDatabase();

        var result = await NewController(db, null).GetAll(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result.Result);
    }

    // ---- Ligacao a contas e transferencias ----

    private static Account NewAccount(Guid userId, string name, decimal balance) => new()
    {
        UserId = userId, Name = name, Type = AccountType.Checking, InitialBalance = balance, Balance = balance
    };

    [Fact]
    public async Task Create_WithOwnAccount_ReturnsAccountName()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var savings = NewAccount(userId, "Savings", 0m);
        db.Accounts.Add(savings);
        await db.SaveChangesAsync();
        var request = Request();
        request.AccountId = savings.Id;

        var result = await NewController(db, userId).Create(request, CancellationToken.None);

        var dto = Assert.IsType<GoalResponseDto>(Assert.IsType<CreatedAtActionResult>(result.Result).Value);
        Assert.Equal(savings.Id, dto.AccountId);
        Assert.Equal("Savings", dto.AccountName);
    }

    [Fact]
    public async Task Create_WithAnotherUsersAccount_Returns404()
    {
        await using var db = NewDatabase();
        var foreign = NewAccount(Guid.NewGuid(), "Not mine", 0m);
        db.Accounts.Add(foreign);
        await db.SaveChangesAsync();
        var request = Request();
        request.AccountId = foreign.Id;

        var result = await NewController(db, Guid.NewGuid()).Create(request, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Empty(db.Goals);
    }

    [Fact]
    public async Task AddContribution_FromAnotherAccount_TransfersMoneyIntoGoalAccount()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var checking = NewAccount(userId, "Checking", 500m);
        var savings = NewAccount(userId, "Savings", 100m);
        db.Accounts.AddRange(checking, savings);
        var goal = NewGoal(userId, "Holiday", current: 100m);
        goal.AccountId = savings.Id;
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).AddContribution(goal.Id,
            new GoalContributionRequestDto { Amount = 75m, FromAccountId = checking.Id }, CancellationToken.None);

        var dto = Assert.IsType<GoalResponseDto>(Assert.IsType<OkObjectResult>(result.Result).Value);
        Assert.Equal(175m, dto.CurrentAmount);
        Assert.Equal(425m, (await db.Accounts.SingleAsync(a => a.Id == checking.Id)).Balance);
        Assert.Equal(175m, (await db.Accounts.SingleAsync(a => a.Id == savings.Id)).Balance);
        var transfer = await db.Transfers.SingleAsync();
        Assert.Equal(checking.Id, transfer.FromAccountId);
        Assert.Equal(savings.Id, transfer.ToAccountId);
        Assert.Equal(75m, transfer.Amount);
        Assert.Equal(goal.Id, transfer.GoalId);
    }

    [Fact]
    public async Task AddContribution_FromGoalAccount_OnlySetsMoneyAside()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var savings = NewAccount(userId, "Savings", 1000m);
        db.Accounts.Add(savings);
        var goal = NewGoal(userId, "Holiday");
        goal.AccountId = savings.Id;
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).AddContribution(goal.Id,
            new GoalContributionRequestDto { Amount = 200m, FromAccountId = savings.Id }, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(200m, (await db.Goals.SingleAsync()).CurrentAmount);
        Assert.Equal(1000m, (await db.Accounts.SingleAsync()).Balance);
        Assert.Empty(db.Transfers);
    }

    [Fact]
    public async Task AddContribution_FromAccountToGoalWithoutAccount_Returns400()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var checking = NewAccount(userId, "Checking", 500m);
        db.Accounts.Add(checking);
        var goal = NewGoal(userId, "Holiday");
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).AddContribution(goal.Id,
            new GoalContributionRequestDto { Amount = 50m, FromAccountId = checking.Id }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(500m, (await db.Accounts.SingleAsync()).Balance);
        Assert.Equal(0m, (await db.Goals.SingleAsync()).CurrentAmount);
    }

    [Fact]
    public async Task AddContribution_FromAnotherUsersAccount_Returns404AndChangesNothing()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var savings = NewAccount(userId, "Savings", 100m);
        var foreign = NewAccount(Guid.NewGuid(), "Not mine", 900m);
        db.Accounts.AddRange(savings, foreign);
        var goal = NewGoal(userId, "Holiday");
        goal.AccountId = savings.Id;
        db.Goals.Add(goal);
        await db.SaveChangesAsync();

        var result = await NewController(db, userId).AddContribution(goal.Id,
            new GoalContributionRequestDto { Amount = 50m, FromAccountId = foreign.Id }, CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result.Result);
        Assert.Equal(900m, (await db.Accounts.SingleAsync(a => a.Id == foreign.Id)).Balance);
        Assert.Equal(100m, (await db.Accounts.SingleAsync(a => a.Id == savings.Id)).Balance);
        Assert.Empty(db.Transfers);
    }

    [Fact]
    public async Task Delete_GoalWithTransfers_KeepsTransfersAndBalances()
    {
        await using var db = NewDatabase();
        var userId = Guid.NewGuid();
        var checking = NewAccount(userId, "Checking", 500m);
        var savings = NewAccount(userId, "Savings", 0m);
        db.Accounts.AddRange(checking, savings);
        var goal = NewGoal(userId, "Holiday");
        goal.AccountId = savings.Id;
        db.Goals.Add(goal);
        await db.SaveChangesAsync();
        var controller = NewController(db, userId);
        await controller.AddContribution(goal.Id,
            new GoalContributionRequestDto { Amount = 120m, FromAccountId = checking.Id }, CancellationToken.None);

        var result = await controller.Delete(goal.Id, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
        Assert.Empty(db.Goals);
        Assert.Null((await db.Transfers.SingleAsync()).GoalId);
        Assert.Equal(120m, (await db.Accounts.SingleAsync(a => a.Id == savings.Id)).Balance);
    }
}
