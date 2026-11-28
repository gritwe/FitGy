using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-guidance")]
public sealed class WorkoutGuidanceController(
    WorkoutProgressionService progression,
    WorkoutRecoveryService recovery) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet("workouts/{workoutId:int}/progression")]
    public async Task<IActionResult> Progression(int workoutId, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        var result = await progression.GetAsync(UserId, workoutId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("workouts/{workoutId:int}/preparation")]
    public async Task<IActionResult> Preparation(int workoutId, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        var result = await progression.PreparationAsync(UserId, workoutId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("missed")]
    public async Task<IActionResult> Missed([FromQuery] DateOnly? asOf, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        var date = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (date == default) return BadRequest("Некорректная дата.");
        return Ok(await recovery.GetMissedAsync(UserId, date, ct));
    }

    public sealed record RecoverRequest(DateOnly Date);

    [HttpPost("workouts/{workoutId:int}/recover")]
    public async Task<IActionResult> Recover(int workoutId,
        [FromBody] RecoverRequest request, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        if (request is null || request.Date == default) return BadRequest("Укажите date.");
        try
        {
            return Ok(await recovery.RescheduleMissedAsync(UserId, workoutId, request.Date,
                DateOnly.FromDateTime(DateTime.UtcNow), ct));
        }
        catch (WorkoutEditingService.EditError e)
        {
            return StatusCode(e.StatusCode, new { error = e.Message });
        }
    }
}
