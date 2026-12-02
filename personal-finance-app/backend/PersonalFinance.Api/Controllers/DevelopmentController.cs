using Microsoft.AspNetCore.Mvc;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Route("dev")]
public class DevelopmentController(
    IDevelopmentDiagnosticsService diagnostics,
    IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("db")]
    public async Task<IActionResult> GetDatabaseCounts(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetDatabaseCountsAsync(cancellationToken));
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetUsersAsync(cancellationToken));
    }

    [HttpGet("users/{userId:guid}/accounts")]
    public async Task<IActionResult> GetAccounts(Guid userId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetAccountsAsync(userId, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/categories")]
    public async Task<IActionResult> GetCategories(Guid userId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetCategoriesAsync(userId, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/transactions")]
    public async Task<IActionResult> GetTransactions(Guid userId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetTransactionsAsync(userId, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/budgets")]
    public async Task<IActionResult> GetBudgets(Guid userId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetBudgetsAsync(userId, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/goals")]
    public async Task<IActionResult> GetGoals(Guid userId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        return Ok(await diagnostics.GetGoalsAsync(userId, cancellationToken));
    }

    [HttpGet("users/{userId:guid}/dashboard")]
    public async Task<IActionResult> GetDashboard(
        Guid userId, int? year, int? month, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        var today = DateTime.UtcNow;
        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;
        if (selectedYear is < 1 or > 9998 || selectedMonth is < 1 or > 12)
            return BadRequest(new { error = "Invalid year or month." });

        var dashboard = await diagnostics.GetDashboardAsync(
            userId, selectedYear, selectedMonth, cancellationToken);
        return dashboard is null
            ? NotFound(new { error = "User not found." })
            : Ok(dashboard);
    }
}
