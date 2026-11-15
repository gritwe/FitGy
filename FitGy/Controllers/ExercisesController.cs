
using FitGy.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;


namespace FitGy.Controllers;

[ApiController]
[Route("api/exercises")]
public class ExercisesController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public ExercisesController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetExercises()
    {
        var exercises = await _context.Exercises
            .AsNoTracking()
            .ToListAsync();

        return Ok(exercises);
    }


    public record CreateExerciseRequest(
        string Name,
        string Description,
        string ExecutionTechnique,
        string DifficultyLevel,
        string Status
    );


    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetExerciseById(int id)
    {
        var exercise = await _context.Exercises
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);

        if (exercise == null)
        {
            return NotFound("Упражнение не найдено");
        }

        return Ok(exercise);
    }


    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateExercise(
        [FromBody] CreateExerciseRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Description) ||
            string.IsNullOrWhiteSpace(request.ExecutionTechnique) ||
            string.IsNullOrWhiteSpace(request.DifficultyLevel) ||
            string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Все поля упражнения обязательны.");
        }

        var exercise = new Exercise
        {
            Name = request.Name,
            Description = request.Description,
            ExecutionTechnique = request.ExecutionTechnique,
            DifficultyLevel = request.DifficultyLevel,
            Status = request.Status
        };

        _context.Exercises.Add(exercise);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetExerciseById),
            new { id = exercise.Id },
            exercise);
    }



    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateExercise(
        int id,
        [FromBody] CreateExerciseRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Description) ||
            string.IsNullOrWhiteSpace(request.ExecutionTechnique) ||
            string.IsNullOrWhiteSpace(request.DifficultyLevel) ||
            string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest("Все поля упражнения обязательны.");
        }

        var exercise = await _context.Exercises
            .FirstOrDefaultAsync(e => e.Id == id);

        if (exercise == null)
        {
            return NotFound("Упражнение не найдено.");
        }

        exercise.Name = request.Name;
        exercise.Description = request.Description;
        exercise.ExecutionTechnique = request.ExecutionTechnique;
        exercise.DifficultyLevel = request.DifficultyLevel;
        exercise.Status = request.Status;

        await _context.SaveChangesAsync();

        return Ok(exercise);
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteExercise(int id)
    {
        var exercise = await _context.Exercises
            .FirstOrDefaultAsync(e => e.Id == id);

        if (exercise == null)
        {
            return NotFound("Упражнение не найдено");
        }

        var usedInPlans = await _context.PlanWorkouts
            .AnyAsync(p => p.ExerciseId == id);

        var usedInResults = await _context.WorkoutResults
            .AnyAsync(r => r.ExerciseId == id);

        if (usedInPlans || usedInResults)
        {
            return Conflict("Нельзя удалить упражнение, которое используется в тренировках");
        }

        _context.Exercises.Remove(exercise);
        await _context.SaveChangesAsync();

        return NoContent();
    }




}
