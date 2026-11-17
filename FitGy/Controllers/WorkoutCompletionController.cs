using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-sessions")]
public sealed class WorkoutCompletionController(WorkoutCompletionService completion) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // POST /api/workout-sessions/workout/42/quick-complete
    [HttpPost("workout/{workoutId:int}/quick-complete")]
    public async Task<IActionResult> QuickComplete(int workoutId, CancellationToken ct)
    {
        if (UserId == null) return Unauthorized();
        try { return Ok(await completion.MarkQuickAsync(UserId, workoutId, ct)); }
        catch (WorkoutCompletionService.CompletionException ex)
        { return StatusCode(ex.StatusCode, new { error = ex.Message }); }
    }

    // POST /api/workout-sessions/workout/42/undo-quick-complete
    [HttpPost("workout/{workoutId:int}/undo-quick-complete")]
    public async Task<IActionResult> UndoQuickComplete(int workoutId, CancellationToken ct)
    {
        if (UserId == null) return Unauthorized();
        try { return Ok(await completion.UndoQuickAsync(UserId, workoutId, ct)); }
        catch (WorkoutCompletionService.CompletionException ex)
        { return StatusCode(ex.StatusCode, new { error = ex.Message }); }
    }
}
