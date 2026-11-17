using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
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

    private IQueryable<WorkoutResult> UserWorkoutResults(string userId)
    {
        return _context.WorkoutResults.Where(r =>
            _context.Workouts.Any(w =>
                w.Id == r.WorkoutId &&
                _context.WorkoutPrograms.Any(p =>
                    p.Id == w.WorkoutProgramId &&
                    p.UserId == userId)));
    }

    private Task<bool> UserOwnsWorkoutAsync(
        int workoutId,
        string userId)
    {
        return _context.Workouts.AnyAsync(w =>
            w.Id == workoutId &&
            _context.WorkoutPrograms.Any(p =>
                p.Id == w.WorkoutProgramId &&
                p.UserId == userId));
    }

    public record WorkoutResultResponse(
        int Id,
        int Sets,
        int Repetitions,
        decimal Weight,
        int DurationSeconds,
        int WorkoutId,
        int ExerciseId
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
            result.ExerciseId
        );
    }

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
                r.ExerciseId))
            .ToListAsync();

        return Ok(results);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutResultById(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var result = await UserWorkoutResults(userId)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (result == null)
            return NotFound("Результат тренировки не найден.");

        return Ok(ToResponse(result));
    }

    public record CreateWorkoutResultRequest(
        int Sets,
        int Repetitions,
        decimal Weight,
        int DurationSeconds,
        int WorkoutId,
        int ExerciseId
    );

    [HttpPost]
    public async Task<IActionResult> CreateWorkoutResult(
        [FromBody] CreateWorkoutResultRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var validationError = ValidateRequest(request);

        if (validationError != null)
            return BadRequest(validationError);

        var ownsWorkout = await UserOwnsWorkoutAsync(
            request.WorkoutId, userId);

        if (!ownsWorkout)
            return NotFound("Тренировка не найдена.");

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
            return BadRequest("Указанное упражнение не существует.");

        var result = new WorkoutResult
        {
            Sets = request.Sets,
            Repetitions = request.Repetitions,
            Weight = request.Weight,
            DurationSeconds = request.DurationSeconds,
            WorkoutId = request.WorkoutId,
            ExerciseId = request.ExerciseId
        };

        _context.WorkoutResults.Add(result);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetWorkoutResultById),
            new { id = result.Id },
            ToResponse(result));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateWorkoutResult(
        int id,
        [FromBody] CreateWorkoutResultRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var result = await UserWorkoutResults(userId)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (result == null)
            return NotFound("Результат тренировки не найден.");

        var validationError = ValidateRequest(request);

        if (validationError != null)
            return BadRequest(validationError);

        // Проверяем владельца целевой тренировки.
        // Это предотвращает перенос результата в чужую программу.
        var ownsTargetWorkout = await UserOwnsWorkoutAsync(
            request.WorkoutId, userId);

        if (!ownsTargetWorkout)
            return NotFound("Тренировка не найдена.");

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
            return BadRequest("Указанное упражнение не существует.");

        result.Sets = request.Sets;
        result.Repetitions = request.Repetitions;
        result.Weight = request.Weight;
        result.DurationSeconds = request.DurationSeconds;
        result.WorkoutId = request.WorkoutId;
        result.ExerciseId = request.ExerciseId;

        await _context.SaveChangesAsync();

        return Ok(ToResponse(result));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteWorkoutResult(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var result = await UserWorkoutResults(userId)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (result == null)
            return NotFound("Результат тренировки не найден.");

        _context.WorkoutResults.Remove(result);

        await _context.SaveChangesAsync();

        return NoContent();
    }

    private static string? ValidateRequest(
        CreateWorkoutResultRequest request)
    {
        if (request.Sets <= 0)
            return "Количество подходов должно быть больше нуля.";

        if (request.Repetitions <= 0)
            return "Количество повторений должно быть больше нуля.";

        if (request.Weight < 0)
            return "Вес не может быть отрицательным.";

        if (request.DurationSeconds <= 0)
            return "Продолжительность должна быть больше нуля.";

        return null;
    }
}