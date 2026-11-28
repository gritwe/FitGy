using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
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

    private async Task<WorkoutProgram?> LockProgramAsync(int id, string userId)
    {
        var rows = await _context.WorkoutPrograms.FromSqlInterpolated($"""
            SELECT * FROM "WorkoutPrograms" WHERE "Id" = {id} AND "UserId" = {userId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync();
        return rows.SingleOrDefault();
    }

    private Task<bool> DateOccupiedAsync(WorkoutProgram program, DateOnly date, int exceptId = 0) =>
        _context.Workouts.AnyAsync(w => w.WorkoutProgramId == program.Id && w.Date == date && w.Id != exceptId);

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

        if (request.Status is not ("Planned" or "Skipped"))
            return "До начала тренировки допустим статус Planned или Skipped.";

        return null;
    }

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

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var workoutProgram = await LockProgramAsync(request.WorkoutProgramId, userId);

        if (workoutProgram == null)
            return NotFound("Тренировочная программа не найдена");

        if (request.Date < workoutProgram.StartDate ||
            request.Date > workoutProgram.EndDate)
        {
            return BadRequest(
                "Дата тренировки должна находиться в периоде программы");
        }
        if (await DateOccupiedAsync(workoutProgram, request.Date))
            return Conflict("На эту дату уже запланирована тренировка в программе.");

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
        await transaction.CommitAsync();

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

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var program = await LockProgramAsync(request.WorkoutProgramId, userId);
        var workout = await _context.LockWorkoutAsync(id, userId, tracked: true);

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

        if (program == null)
            return NotFound("Тренировочная программа не найдена.");

        if (request.Date < program.StartDate ||
            request.Date > program.EndDate)
        {
            return BadRequest(
                "Дата тренировки должна находиться в периоде программы.");
        }
        if (await DateOccupiedAsync(program, request.Date, id))
            return Conflict("На эту дату уже запланирована тренировка в программе.");

        workout.Date = request.Date;
        workout.DurationMinutes = request.DurationMinutes;
        workout.SequenceNumber = request.SequenceNumber;
        workout.Status = request.Status;
        workout.WorkoutProgramId = request.WorkoutProgramId;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(ToResponse(workout));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteWorkout(int id)
    {
        var userId = CurrentUserId;

        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var workout = await _context.LockWorkoutAsync(id, userId, tracked: true);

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
        await transaction.CommitAsync();

        return NoContent();
    }
}
