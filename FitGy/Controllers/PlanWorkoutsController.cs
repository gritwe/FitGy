
using FitGy.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using FitGy.Models;
using Microsoft.AspNetCore.Authorization;


namespace FitGy.Controllers;

[ApiController]
[Route("api/plan-workouts")]
public class PlanWorkoutsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public PlanWorkoutsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetPlanWorkouts()
    {
        var planWorkouts = await _context.PlanWorkouts
            .AsNoTracking()
            .OrderBy(p => p.WorkoutId)
            .ThenBy(p => p.Id)
            .ToListAsync();

        return Ok(planWorkouts);
    }



    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetPlanWorkoutById(int id)
    {
        var planWorkout = await _context.PlanWorkouts
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        if (planWorkout == null)
        {
            return NotFound("Запись плана тренировки не найдена.");
        }

        return Ok(planWorkout);
    }


    public record CreatePlanWorkoutRequest(
        int Sets,
        int Repetitions,
        decimal Weight,
        int WorkoutId,
        int ExerciseId
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreatePlanWorkout(
        [FromBody] CreatePlanWorkoutRequest request)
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

        var planWorkout = new PlanWorkout
        {
            Sets = request.Sets,
            Repetitions = request.Repetitions,
            Weight = request.Weight,
            WorkoutId = request.WorkoutId,
            ExerciseId = request.ExerciseId
        };

        _context.PlanWorkouts.Add(planWorkout);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetPlanWorkoutById),
            new { id = planWorkout.Id },
            planWorkout);
    }


    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdatePlanWorkout(
        int id,
        [FromBody] CreatePlanWorkoutRequest request)
    {
        if (request.Sets <= 0)
        {
            return BadRequest("Количество подходов должно быть больше нуля");
        }

        if (request.Repetitions <= 0)
        {
            return BadRequest("Количество повторений должно быть больше нуля");
        }

        if (request.Weight < 0)
        {
            return BadRequest("Вес не может быть отрицательным");
        }

        var planWorkout = await _context.PlanWorkouts
            .FirstOrDefaultAsync(p => p.Id == id);

        if (planWorkout == null)
        {
            return NotFound("Запись плана тренировки не найдена");
        }

        var workoutExists = await _context.Workouts
            .AnyAsync(w => w.Id == request.WorkoutId);

        if (!workoutExists)
        {
            return BadRequest("Указанная тренировка не существует");
        }

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
        {
            return BadRequest("Указанное упражнение не существует");
        }

        planWorkout.Sets = request.Sets;
        planWorkout.Repetitions = request.Repetitions;
        planWorkout.Weight = request.Weight;
        planWorkout.WorkoutId = request.WorkoutId;
        planWorkout.ExerciseId = request.ExerciseId;

        await _context.SaveChangesAsync();

        return Ok(planWorkout);
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeletePlanWorkout(int id)
    {
        var planWorkout = await _context.PlanWorkouts
            .FirstOrDefaultAsync(p => p.Id == id);

        if (planWorkout == null)
        {
            return NotFound("Запись плана тренировки не найдена");
        }

        _context.PlanWorkouts.Remove(planWorkout);

        await _context.SaveChangesAsync();

        return NoContent();
    }




}
