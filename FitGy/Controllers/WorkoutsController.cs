
using FitGy.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;


namespace FitGy.Controllers;

[ApiController]
[Route("api/workouts")]
public class WorkoutsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public WorkoutsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetWorkouts()
    {
        var workouts = await _context.Workouts
            .AsNoTracking()
            .OrderBy(w => w.Date)
            .ToListAsync();

        return Ok(workouts);
    }


    public record CreateWorkoutRequest(
        DateOnly Date,
        int DurationMinutes,
        int SequenceNumber,
        string Status,
        int WorkoutProgramId
    );


    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutById(int id)
    {
        var workout = await _context.Workouts
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == id);

        if (workout == null)
        {
            return NotFound("Тренировка не найдена.");
        }

        return Ok(workout);
    }


    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateWorkout(
        [FromBody] CreateWorkoutRequest request)
    {
        if (request.Date == default)
        {
            return BadRequest("Укажите корректную дату тренировки");
        }

        if (request.DurationMinutes <= 0)
        {
            return BadRequest(
                "Продолжительность тренировки должна быть больше нуля");
        }

        if (request.SequenceNumber <= 0)
        {
            return BadRequest(
                "Порядковый номер тренировки должен быть больше нуля");
        }

        if (string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Статус тренировки обязателен");
        }

        var workoutProgram = await _context.WorkoutPrograms
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.WorkoutProgramId);

        if (workoutProgram == null)
        {
            return BadRequest("Указанная тренировочная программа не существует");
        }

        if (request.Date < workoutProgram.StartDate ||
            request.Date > workoutProgram.EndDate)
        {
            return BadRequest(
                "Дата тренировки должна находиться в периоде программы");
        }

        var workout = new Workout
        {
            Date = request.Date,
            DurationMinutes = request.DurationMinutes,
            SequenceNumber = request.SequenceNumber,
            Status = request.Status,
            WorkoutProgramId = request.WorkoutProgramId
        };

        _context.Workouts.Add(workout);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetWorkoutById),
            new { id = workout.Id },
            workout);
    }



    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateWorkout(
        int id,
        [FromBody] CreateWorkoutRequest request)
    {
        if (request.Date == default)
        {
            return BadRequest("Укажите корректную дату тренировки");
        }

        if (request.DurationMinutes <= 0)
        {
            return BadRequest(
                "Продолжительность тренировки должна быть больше нуля");
        }

        if (request.SequenceNumber <= 0)
        {
            return BadRequest(
                "Порядковый номер тренировки должен быть больше нуля");
        }

        if (string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Статус тренировки обязателен");
        }

        var workout = await _context.Workouts
            .FirstOrDefaultAsync(w => w.Id == id);

        if (workout == null)
        {
            return NotFound("Тренировка не найдена");
        }

        var workoutProgram = await _context.WorkoutPrograms
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.WorkoutProgramId);

        if (workoutProgram == null)
        {
            return BadRequest("Указанная тренировочная программа не существует");
        }

        if (request.Date < workoutProgram.StartDate ||
            request.Date > workoutProgram.EndDate)
        {
            return BadRequest(
                "Дата тренировки должна находиться в периоде программы");
        }

        workout.Date = request.Date;
        workout.DurationMinutes = request.DurationMinutes;
        workout.SequenceNumber = request.SequenceNumber;
        workout.Status = request.Status;
        workout.WorkoutProgramId = request.WorkoutProgramId;

        await _context.SaveChangesAsync();

        return Ok(workout);
    }



    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteWorkout(int id)
    {
        var workout = await _context.Workouts
            .FirstOrDefaultAsync(w => w.Id == id);

        if (workout == null)
        {
            return NotFound("Тренировка не найдена");
        }

        var hasPlannedExercises = await _context.PlanWorkouts
            .AnyAsync(p => p.WorkoutId == id);

        var hasResults = await _context.WorkoutResults
            .AnyAsync(r => r.WorkoutId == id);

        if (hasPlannedExercises || hasResults)
        {
            return Conflict("Нельзя удалить тренировку, содержащую упражнения или результаты");
        }

        _context.Workouts.Remove(workout);
        await _context.SaveChangesAsync();

        return NoContent();
    }


}
