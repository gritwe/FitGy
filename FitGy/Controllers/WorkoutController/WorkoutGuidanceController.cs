using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-guidance")]
public sealed class WorkoutGuidanceController(WorkoutEditingService editing) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet("workouts/{workoutId:int}/preparation")]
    public async Task<IActionResult> Preparation(int workoutId, CancellationToken ct)
    {
        if (UserId is null) return Unauthorized();
        var result = await editing.PreparationAsync(UserId, workoutId, ct);
        return result is null ? NotFound() : Ok(result);
    }

}
