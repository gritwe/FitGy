using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-live")]
public sealed class WorkoutLiveController(WorkoutLiveService live) : ControllerBase
{
    private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private async Task<IActionResult> Execute(Func<string, Task<object>> action)
    {
        if (CurrentUserId is null) return Unauthorized();
        try { return Ok(await action(CurrentUserId)); }
        catch (WorkoutLiveService.LiveException e)
        { return StatusCode(e.Status, new { error = e.Message }); }
    }

    [HttpGet("workout/{workoutId:int}")]
    public Task<IActionResult> State(int workoutId, CancellationToken ct) =>
        Execute(u => live.GetWorkoutState(u, workoutId, ct));

    [HttpPost("workout/{workoutId:int}/start-or-restore")]
    public Task<IActionResult> StartOrRestore(int workoutId, CancellationToken ct) =>
        Execute(u => live.StartOrRestore(u, workoutId, ct));

    [HttpPost("{sessionId:int}/pause")]
    public Task<IActionResult> Pause(int sessionId, CancellationToken ct) =>
        Execute(u => live.Pause(u, sessionId, ct));

    [HttpPost("{sessionId:int}/resume")]
    public Task<IActionResult> Resume(int sessionId, CancellationToken ct) =>
        Execute(u => live.Resume(u, sessionId, ct));

    [HttpPost("{sessionId:int}/rest/start")]
    public Task<IActionResult> StartRest(int sessionId, [FromBody] WorkoutLiveService.RestInput request,
        CancellationToken ct) => Execute(u => live.StartRest(u, sessionId, request, ct));

    [HttpPost("{sessionId:int}/rest/stop")]
    public Task<IActionResult> StopRest(int sessionId, CancellationToken ct) =>
        Execute(u => live.StopRest(u, sessionId, ct));

    [HttpPut("{sessionId:int}/exercises/{exerciseId:int}/sets/{setNumber:int}")]
    public Task<IActionResult> SaveSet(int sessionId, int exerciseId, int setNumber,
        [FromBody] WorkoutLiveService.SetInput request, CancellationToken ct) =>
        Execute(u => live.UpsertSet(u, sessionId, exerciseId, setNumber, request, ct));

    [HttpPost("{sessionId:int}/replace-exercise")]
    public Task<IActionResult> Replace(int sessionId,
        [FromBody] WorkoutLiveService.ReplacementInput request, CancellationToken ct) =>
        Execute(u => live.ReplaceExercise(u, sessionId, request, ct));

    [HttpPost("{sessionId:int}/finish")]
    public Task<IActionResult> Finish(int sessionId,
        [FromBody] WorkoutLiveService.FinishInput request, CancellationToken ct) =>
        Execute(u => live.Finish(u, sessionId, request, ct));
}
