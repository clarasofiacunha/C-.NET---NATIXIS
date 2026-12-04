using Microsoft.AspNetCore.Mvc;
using PersonalFinance.Application.Abstractions.Diagnostics;

namespace PersonalFinance.Api.Controllers;

[ApiController]
public sealed class HealthController(
    IDatabaseHealthCheck databaseHealthCheck) : ControllerBase
{
    [HttpGet("/")]
    public IActionResult GetApiStatus() => Ok(new
    {
        application = "Personal Finance API",
        status = "online",
        utc = DateTime.UtcNow
    });

    [HttpGet("health")]
    public async Task<IActionResult> GetHealth(CancellationToken cancellationToken)
    {
        return await databaseHealthCheck.IsDatabaseAvailableAsync(cancellationToken)
            ? Ok(new { api = "online", database = "connected" })
            : DatabaseUnavailable();
    }

    private ObjectResult DatabaseUnavailable() =>
        Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Database unavailable",
            detail: "The database connection could not be established.");
}
