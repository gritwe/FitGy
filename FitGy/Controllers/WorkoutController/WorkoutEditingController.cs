using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-editing")]
public sealed class WorkoutEditingController(WorkoutEditingService editor) : ControllerBase
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private async Task<IActionResult> Handle(Func<string, Task<object>> action)
    {
        if (string.IsNullOrEmpty(UserId)) return Unauthorized();
        try { return Ok(await action(UserId)); }
        catch (WorkoutEditingService.EditError ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpGet("workouts/{workoutId:int}")]
    public Task<IActionResult> Card(int workoutId, CancellationToken ct) =>
        Handle(async userId => await editor.GetCardAsync(userId, workoutId, ct));

    [HttpGet("workouts/{workoutId:int}/exercises/{planId:int}/alternatives")]
    public Task<IActionResult> Alternatives(int workoutId, int planId, [FromQuery] int limit = 20,
        CancellationToken ct = default) =>
        Handle(async userId => await editor.GetAlternativesAsync(userId, workoutId, planId, limit, ct));

    [HttpPut("workouts/{workoutId:int}/exercises/{planId:int}/replace")]
    public Task<IActionResult> Replace(int workoutId, int planId,
        [FromBody] WorkoutEditingService.ChangeExerciseRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.ReplaceExerciseAsync(userId, workoutId, planId, request, ct));

    [HttpPost("workouts/{workoutId:int}/exercises")]
    public Task<IActionResult> Add(int workoutId, WorkoutEditingService.ChangeExerciseRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.AddExerciseAsync(userId, workoutId, request.ExerciseId, ct));

    [HttpDelete("workouts/{workoutId:int}/exercises/{planId:int}")]
    public Task<IActionResult> Remove(int workoutId, int planId, CancellationToken ct) =>
        Handle(async userId => await editor.RemoveExerciseAsync(userId, workoutId, planId, ct));

    [HttpPut("workouts/{workoutId:int}/exercises/order")]
    public Task<IActionResult> Reorder(int workoutId, WorkoutEditingService.ExerciseOrderRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.ReorderAsync(userId, workoutId, request.PlanIds, ct));

    [HttpPut("workouts/{workoutId:int}/exercises/{planId:int}/load")]
    public Task<IActionResult> Load(int workoutId, int planId,
        [FromBody] WorkoutEditingService.ChangeLoadRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.ChangeLoadAsync(userId, workoutId, planId, request, ct));

    [HttpPut("workouts/{workoutId:int}/reschedule")]
    public Task<IActionResult> Reschedule(int workoutId,
        [FromBody] WorkoutEditingService.RescheduleRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.RescheduleAsync(userId, workoutId, request, ct));

    [HttpPut("workouts/{workoutId:int}/skipped")]
    public Task<IActionResult> SetSkipped(int workoutId, [FromBody] WorkoutEditingService.SkipRequest request,
        CancellationToken ct) =>
        Handle(async userId => await editor.SetSkippedAsync(userId, workoutId, request.Skipped, ct));
}
