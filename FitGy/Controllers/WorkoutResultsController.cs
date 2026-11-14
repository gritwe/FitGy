
using FitGy.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using FitGy.Models;
using Microsoft.AspNetCore.Authorization;

namespace FitGy.Controllers;

[ApiController]
[Route("api/workout-results")]
public class WorkoutResultsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public WorkoutResultsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetWorkoutResults()
    {
        var workoutResults = await _context.WorkoutResults
            .AsNoTracking()
            .OrderBy(r => r.WorkoutId)
            .ThenBy(r => r.Id)
            .ToListAsync();

        return Ok(workoutResults);
    }


    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutResultById(int id)
    {
        var workoutResult = await _context.WorkoutResults
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (workoutResult == null)
        {
            return NotFound("Результат тренировки не найден.");
        }

        return Ok(workoutResult);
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
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateWorkoutResult(
        [FromBody] CreateWorkoutResultRequest request)
    {
        if (request.Sets <= 0)
        {
            return BadRequest("Количество подходов должно быть больше нуля.");
        }

        if (request.Repetitions <= 0)
        {
            return BadRequest("Количество повторений должно быть больше нуля.");
        }

        if (request.Weight < 0)
        {
            return BadRequest("Вес не может быть отрицательным.");
        }

        if (request.DurationSeconds <= 0)
        {
            return BadRequest("Продолжительность должна быть больше нуля.");
        }

        var workoutExists = await _context.Workouts
            .AnyAsync(w => w.Id == request.WorkoutId);

        if (!workoutExists)
        {
            return BadRequest("Указанная тренировка не существует.");
        }

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
        {
            return BadRequest("Указанное упражнение не существует.");
        }

        var workoutResult = new WorkoutResult
        {
            Sets = request.Sets,
            Repetitions = request.Repetitions,
            Weight = request.Weight,
            DurationSeconds = request.DurationSeconds,
            WorkoutId = request.WorkoutId,
            ExerciseId = request.ExerciseId
        };

        _context.WorkoutResults.Add(workoutResult);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetWorkoutResultById),
            new { id = workoutResult.Id },
            workoutResult);
    }


    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateWorkoutResult(
        int id,
        [FromBody] CreateWorkoutResultRequest request)
    {
        if (request.Sets <= 0)
        {
            return BadRequest("Количество подходов должно быть больше нуля.");
        }

        if (request.Repetitions <= 0)
        {
            return BadRequest("Количество повторений должно быть больше нуля.");
        }

        if (request.Weight < 0)
        {
            return BadRequest("Вес не может быть отрицательным.");
        }

        if (request.DurationSeconds <= 0)
        {
            return BadRequest("Продолжительность должна быть больше нуля.");
        }

        var workoutResult = await _context.WorkoutResults
            .FirstOrDefaultAsync(r => r.Id == id);

        if (workoutResult == null)
        {
            return NotFound("Результат тренировки не найден.");
        }

        var workoutExists = await _context.Workouts
            .AnyAsync(w => w.Id == request.WorkoutId);

        if (!workoutExists)
        {
            return BadRequest("Указанная тренировка не существует.");
        }

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
        {
            return BadRequest("Указанное упражнение не существует.");
        }

        workoutResult.Sets = request.Sets;
        workoutResult.Repetitions = request.Repetitions;
        workoutResult.Weight = request.Weight;
        workoutResult.DurationSeconds = request.DurationSeconds;
        workoutResult.WorkoutId = request.WorkoutId;
        workoutResult.ExerciseId = request.ExerciseId;

        await _context.SaveChangesAsync();

        return Ok(workoutResult);
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteWorkoutResult(int id)
    {
        var workoutResult = await _context.WorkoutResults
            .FirstOrDefaultAsync(r => r.Id == id);

        if (workoutResult == null)
        {
            return NotFound("Результат тренировки не найден.");
        }

        _context.WorkoutResults.Remove(workoutResult);

        await _context.SaveChangesAsync();

        return NoContent();
    }



}
