using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.Application.DTOs.Goals;
using PersonalFinance.Application.Services;

namespace PersonalFinance.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/goals")]
public sealed class GoalsController(IGoalService goals) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("List savings goals")]
    [EndpointDescription("Returns the authenticated user's goals, with the nearest deadline first and goals without a deadline last.")]
    public async Task<ActionResult<List<GoalResponseDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return Ok(await goals.GetAllAsync(userId, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [EndpointSummary("Get a savings goal")]
    public async Task<ActionResult<GoalResponseDto>> GetById(
        Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var goal = await goals.GetByIdAsync(userId, id, cancellationToken);
        return goal is null ? NotFound() : Ok(goal);
    }

    [HttpGet("{id:guid}/contributions")]
    [EndpointSummary("List goal contributions")]
    [EndpointDescription("Returns the authenticated user's contribution history for a savings goal, newest first.")]
    public async Task<ActionResult<List<GoalContributionResponseDto>>> GetContributions(
        Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await goals.GetContributionsAsync(userId, id, cancellationToken);
        return MapOperation(result);
    }

    [HttpPut("{id:guid}/contributions/{contributionId:guid}")]
    [EndpointSummary("Edit a goal contribution")]
    [EndpointDescription("Corrects the amount or date of a contribution and adjusts the linked goal and account balances.")]
    public async Task<ActionResult<GoalContributionResponseDto>> UpdateContribution(
        Guid id,
        Guid contributionId,
        UpdateGoalContributionRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await goals.UpdateContributionAsync(
            userId, id, contributionId, request, cancellationToken);
        return MapOperation(result);
    }

    [HttpDelete("{id:guid}/contributions/{contributionId:guid}")]
    [EndpointSummary("Delete a goal contribution")]
    [EndpointDescription("Removes a contribution and reverses its linked account transfer, if any.")]
    public async Task<IActionResult> DeleteContribution(
        Guid id, Guid contributionId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return MapDeleteResult(await goals.DeleteContributionAsync(
            userId, id, contributionId, cancellationToken));
    }

    [HttpPost]
    [EndpointSummary("Create a savings goal")]
    public async Task<ActionResult<GoalResponseDto>> Create(
        GoalRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await goals.CreateAsync(userId, request, cancellationToken);
        if (result.Status != GoalOperationStatus.Success)
            return MapFailure<GoalResponseDto>(result.Status, result.Error);

        var goal = result.Value
            ?? throw new InvalidOperationException("A successful goal creation must return a goal.");
        return CreatedAtAction(nameof(GetById), new { id = goal.Id }, goal);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Replace a savings goal")]
    public async Task<ActionResult<GoalResponseDto>> Update(
        Guid id, GoalRequestDto request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return MapOperation(await goals.UpdateAsync(
            userId, id, request, cancellationToken));
    }

    [HttpPost("{id:guid}/contributions")]
    [EndpointSummary("Add money to a savings goal")]
    [EndpointDescription(
        "Adds a positive amount to the goal. When fromAccountId is another account than the goal's account, " +
        "the money is transferred between the two accounts (the total balance does not change). " +
        "When it is the goal's account, or omitted, the money is only set aside for the goal.")]
    public async Task<ActionResult<GoalResponseDto>> AddContribution(
        Guid id,
        GoalContributionRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return MapOperation(await goals.AddContributionAsync(
            userId, id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Delete a savings goal")]
    [EndpointDescription("Deletes the goal. The money stays in the accounts; past transfers are kept.")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return MapDeleteResult(await goals.DeleteAsync(userId, id, cancellationToken));
    }

    private ActionResult<T> MapOperation<T>(GoalOperationResult<T> result)
        where T : class
    {
        if (result.Status == GoalOperationStatus.Success)
        {
            return result.Value is { } value
                ? Ok(value)
                : throw new InvalidOperationException(
                    "A successful goal operation must return a value.");
        }

        return MapFailure<T>(result.Status, result.Error);
    }

    private ActionResult<T> MapFailure<T>(GoalOperationStatus status, string? error)
        where T : class =>
        status switch
        {
            GoalOperationStatus.InvalidRequest => BadRequest(new { error }),
            GoalOperationStatus.NotFound when error is null => NotFound(),
            GoalOperationStatus.NotFound => NotFound(new { error }),
            GoalOperationStatus.Conflict => Conflict(new { error }),
            _ => throw new InvalidOperationException("Unknown goal operation status.")
        };

    private IActionResult MapDeleteResult(GoalDeleteResult result) =>
        result.Status switch
        {
            GoalOperationStatus.Success => NoContent(),
            GoalOperationStatus.NotFound => NotFound(),
            GoalOperationStatus.Conflict => Conflict(new { error = result.Error }),
            _ => throw new InvalidOperationException("Unknown goal deletion result.")
        };

    private bool TryGetUserId(out Guid userId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
}
