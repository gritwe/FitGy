
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/workout-results")]
[Authorize]
public class WorkoutResultsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly UserManager<User> _userManager;

    public WorkoutResultsController(
        FitGyDbContext context,
        UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private string? CurrentUserId =>
        _userManager.GetUserId(User);

    private IQueryable<WorkoutResult> UserWorkoutResults(
        string userId)
    {
        return _context.WorkoutResults.Where(r =>
            _context.Workouts.Any(w =>
                w.Id == r.WorkoutId &&
                _context.WorkoutPrograms.Any(p =>
                    p.Id == w.WorkoutProgramId &&
                    p.UserId == userId)));
    }

    public record WorkoutResultResponse(
        int Id,
        int Sets,
        int Repetitions,
        decimal Weight,
        int DurationSeconds,
        int WorkoutId,
        int ExerciseId,
        int? WorkoutSessionId
    );

    private static WorkoutResultResponse ToResponse(
        WorkoutResult result)
    {
        return new WorkoutResultResponse(
            result.Id,
            result.Sets,
            result.Repetitions,
            result.Weight,
            result.DurationSeconds,
            result.WorkoutId,
            result.ExerciseId,
            result.WorkoutSessionId
        );
    }

    // Получить результаты текущего пользователя
    [HttpGet]
    public async Task<IActionResult> GetWorkoutResults()
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var results = await UserWorkoutResults(userId)
            .AsNoTracking()
            .OrderBy(r => r.WorkoutId)
            .ThenBy(r => r.Id)
            .Select(r => new WorkoutResultResponse(
                r.Id,
                r.Sets,
                r.Repetitions,
                r.Weight,
                r.DurationSeconds,
                r.WorkoutId,
                r.ExerciseId,
                r.WorkoutSessionId))
            .ToListAsync();

        return Ok(results);
    }

    // Получить конкретный результат
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutResultById(
        int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var result = await UserWorkoutResults(userId)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (result == null)
        {
            return NotFound(
                "Результат тренировки не найден.");
        }

        return Ok(ToResponse(result));
    }

    // Старый API создания отключён
    [HttpPost]
    public IActionResult CreateWorkoutResult()
    {
        return StatusCode(
            StatusCodes.Status410Gone,
            "Создание результатов перенесено " +
            "в API тренировочных сессий.");
    }

    // Старый API изменения отключён
    [HttpPut("{id:int}")]
    public IActionResult UpdateWorkoutResult(int id)
    {
        return StatusCode(
            StatusCodes.Status410Gone,
            "Изменение результатов через этот API отключено.");
    }

    // Старый API удаления отключён
    [HttpDelete("{id:int}")]
    public IActionResult DeleteWorkoutResult(int id)
    {
        return StatusCode(
            StatusCodes.Status410Gone,
            "Удаление результатов через этот API отключено.");
    }
}
