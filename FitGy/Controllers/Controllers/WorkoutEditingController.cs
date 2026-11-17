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

    /// <summary>Карточка занятия и упорядоченный список упражнений.</summary>
    [HttpGet("workouts/{workoutId:int}")]
    public Task<IActionResult> Card(int workoutId, CancellationToken ct) =>
        Handle(async userId => await editor.GetCardAsync(userId, workoutId, ct));

    /// <summary>Совместимые по основным мышцам и оборудованию упражнения для замены.</summary>
    [HttpGet("workouts/{workoutId:int}/exercises/{planId:int}/alternatives")]
    public Task<IActionResult> Alternatives(int workoutId, int planId, [FromQuery] int limit = 20,
        CancellationToken ct = default) =>
        Handle(async userId => await editor.GetAlternativesAsync(userId, workoutId, planId, limit, ct));

    /// <summary>Замена одного упражнения в ещё не начатой тренировке.</summary>
    [HttpPut("workouts/{workoutId:int}/exercises/{planId:int}/replace")]
    public Task<IActionResult> Replace(int workoutId, int planId,
        [FromBody] WorkoutEditingService.ChangeExerciseRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.ReplaceExerciseAsync(userId, workoutId, planId, request, ct));

    /// <summary>Изменение нагрузки и примечаний одного планового упражнения.</summary>
    [HttpPut("workouts/{workoutId:int}/exercises/{planId:int}/load")]
    public Task<IActionResult> Load(int workoutId, int planId,
        [FromBody] WorkoutEditingService.ChangeLoadRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.ChangeLoadAsync(userId, workoutId, planId, request, ct));

    /// <summary>Перенос занятия на свободный день той же программы.</summary>
    [HttpPut("workouts/{workoutId:int}/reschedule")]
    public Task<IActionResult> Reschedule(int workoutId,
        [FromBody] WorkoutEditingService.RescheduleRequest request, CancellationToken ct) =>
        Handle(async userId => await editor.RescheduleAsync(userId, workoutId, request, ct));
}
