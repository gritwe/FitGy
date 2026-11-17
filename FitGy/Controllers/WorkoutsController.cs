
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workouts")]
public class WorkoutsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly UserManager<User> _userManager;

    public WorkoutsController(
        FitGyDbContext context,
        UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private string? CurrentUserId =>
        _userManager.GetUserId(User);

    public record CreateWorkoutRequest(
        DateOnly Date,
        int DurationMinutes,
        int SequenceNumber,
        string Status,
        int WorkoutProgramId
    );

    public record WorkoutResponse(
        int Id,
        DateOnly Date,
        int DurationMinutes,
        int SequenceNumber,
        string Status,
        int WorkoutProgramId
    );

    private static WorkoutResponse ToResponse(Workout workout)
    {
        return new WorkoutResponse(
            workout.Id,
            workout.Date,
            workout.DurationMinutes,
            workout.SequenceNumber,
            workout.Status,
            workout.WorkoutProgramId
        );
    }

    private static string? ValidateRequest(
        CreateWorkoutRequest request)
    {
        if (request.Date == default)
            return "Укажите корректную дату тренировки";

        if (request.DurationMinutes <= 0)
            return "Продолжительность тренировки должна быть больше нуля";

        if (request.SequenceNumber <= 0)
            return "Порядковый номер тренировки должен быть больше нуля";

        if (string.IsNullOrWhiteSpace(request.Status))
            return "Статус тренировки обязателен";

        return null;
    }

    // GET: api/workouts
    [HttpGet]
    public async Task<IActionResult> GetWorkouts()
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var workouts = await _context.Workouts
            .AsNoTracking()
            .Where(w => _context.WorkoutPrograms.Any(p =>
                p.Id == w.WorkoutProgramId &&
                p.UserId == userId))
            .OrderBy(w => w.Date)
            .Select(w => new WorkoutResponse(
                w.Id,
                w.Date,
                w.DurationMinutes,
                w.SequenceNumber,
                w.Status,
                w.WorkoutProgramId))
            .ToListAsync();

        return Ok(workouts);
    }

    // GET: api/workouts/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWorkoutById(int id)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var workout = await _context.Workouts
            .AsNoTracking()
            .Where(w =>
                w.Id == id &&
                _context.WorkoutPrograms.Any(p =>
                    p.Id == w.WorkoutProgramId &&
                    p.UserId == userId))
            .Select(w => new WorkoutResponse(
                w.Id,
                w.Date,
                w.DurationMinutes,
                w.SequenceNumber,
                w.Status,
                w.WorkoutProgramId))
            .FirstOrDefaultAsync();

        if (workout == null)
            return NotFound("Тренировка не найдена");

        return Ok(workout);
    }

    // POST: api/workouts
    [HttpPost]
    public async Task<IActionResult> CreateWorkout(
        [FromBody] CreateWorkoutRequest request)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var error = ValidateRequest(request);

        if (error != null)
            return BadRequest(error);

        var workoutProgram = await _context.WorkoutPrograms
            .AsNoTracking()
            .FirstOrDefaultAsync(p =>
                p.Id == request.WorkoutProgramId &&
                p.UserId == userId);

        if (workoutProgram == null)
            return NotFound("Тренировочная программа не найдена");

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
            ToResponse(workout));
    }


    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateWorkout(
        int id,
        [FromBody] CreateWorkoutRequest request)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var error = ValidateRequest(request);

        if (error != null)
            return BadRequest(error);

        var workout = await _context.Workouts
            .FirstOrDefaultAsync(w =>
                w.Id == id &&
                w.WorkoutProgram.UserId == userId);

        if (workout == null)
            return NotFound("Тренировка не найдена.");

        var hasSession = await _context.WorkoutSessions
            .AnyAsync(s => s.WorkoutId == id);

        var hasResults = await _context.WorkoutResults
            .AnyAsync(r => r.WorkoutId == id);

        if (hasSession || hasResults)
        {
            return Conflict(
                "Нельзя изменять тренировку после её начала " +
                "или появления результатов.");
        }

        var program = await _context.WorkoutPrograms
            .AsNoTracking()
            .FirstOrDefaultAsync(p =>
                p.Id == request.WorkoutProgramId &&
                p.UserId == userId);

        if (program == null)
            return NotFound("Тренировочная программа не найдена.");

        if (request.Date < program.StartDate ||
            request.Date > program.EndDate)
        {
            return BadRequest(
                "Дата тренировки должна находиться в периоде программы.");
        }

        workout.Date = request.Date;
        workout.DurationMinutes = request.DurationMinutes;
        workout.SequenceNumber = request.SequenceNumber;
        workout.Status = request.Status;
        workout.WorkoutProgramId = request.WorkoutProgramId;

        await _context.SaveChangesAsync();

        return Ok(ToResponse(workout));
    }


    // DELETE: api/workouts/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteWorkout(int id)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var workout = await _context.Workouts
            .FirstOrDefaultAsync(w =>
                w.Id == id &&
                _context.WorkoutPrograms.Any(p =>
                    p.Id == w.WorkoutProgramId &&
                    p.UserId == userId));

        if (workout == null)
            return NotFound("Тренировка не найдена");

        var hasPlannedExercises = await _context.PlanWorkouts
            .AnyAsync(p => p.WorkoutId == id);

        var hasResults = await _context.WorkoutResults
            .AnyAsync(r => r.WorkoutId == id);

        var hasSession = await _context.WorkoutSessions
    .AnyAsync(s => s.WorkoutId == id);

        if (hasPlannedExercises || hasResults || hasSession)
        {
            return Conflict(
                "Нельзя удалить тренировку, содержащую " +
                "упражнения, результаты или тренировочную сессию.");
        }

        _context.Workouts.Remove(workout);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
