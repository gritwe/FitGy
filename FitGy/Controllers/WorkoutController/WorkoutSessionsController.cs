using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-sessions")]
public class WorkoutSessionsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly UserManager<User> _userManager;

    public WorkoutSessionsController(
        FitGyDbContext context,
        UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private string? CurrentUserId =>
        _userManager.GetUserId(User);

    public record StartWorkoutRequest(int WorkoutId);

    public record WorkoutSessionResponse(
        int Id,
        int WorkoutId,
        DateTime StartedAtUtc,
        DateTime? CompletedAtUtc,
        string Status,
        string? CompletionMode
    );

    public record SaveWorkoutSetRequest(
        int SetNumber,
        int Repetitions,
        decimal? Weight,
        int? DurationSeconds,
        bool IsCompleted,
        int? RepsInReserve = null
    );

    public record SaveExerciseResultRequest(
        int ExerciseId,
        List<SaveWorkoutSetRequest> Sets
    );

    private static WorkoutSessionResponse ToResponse(
        WorkoutSession session)
    {
        return new WorkoutSessionResponse(
            session.Id,
            session.WorkoutId,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            session.Status,
            session.CompletionMode
        );
    }

    private static string? ValidateSets(
        SaveExerciseResultRequest request)
    {
        if (request.ExerciseId <= 0)
            return "Некорректный идентификатор упражнения.";

        if (request.Sets == null || request.Sets.Count == 0)
            return "Необходимо указать хотя бы один подход.";

        if (request.Sets.Any(s => s.SetNumber is < 1 or > 100))
            return "Номер подхода должен быть больше нуля.";

        if (request.Sets.Any(s => s.Repetitions is < 0 or > 1000))
            return "Количество повторений не может быть отрицательным.";

        if (request.Sets.Any(s => s.Weight is < 0 or > 999999.99m))
            return "Вес не может быть отрицательным.";

        if (request.Sets.Any(s => s.DurationSeconds is < 0 or > 86400 || s.RepsInReserve is < 0 or > 20))
            return "Длительность не может быть отрицательной.";

        if (request.Sets.Select(s => s.SetNumber).Distinct().Count()
            != request.Sets.Count)
        {
            return "Номера подходов не должны повторяться.";
        }

        return null;
    }

    private static List<WorkoutSet> BuildSets(
        int workoutResultId,
        IEnumerable<SaveWorkoutSetRequest> sets)
    {
        return sets.Select(s => new WorkoutSet
        {
            WorkoutResultId = workoutResultId,
            SetNumber = s.SetNumber,
            Repetitions = s.Repetitions,
            Weight = s.Weight,
            DurationSeconds = s.DurationSeconds,
            IsCompleted = s.IsCompleted,
            RepsInReserve = s.RepsInReserve
        }).ToList();
    }

    private async Task<bool> IsPlannedExerciseAsync(
        int workoutId,
        int exerciseId)
    {
        return await _context.PlanWorkouts.AnyAsync(p =>
            p.WorkoutId == workoutId &&
            p.ExerciseId == exerciseId);
    }

    [HttpPost("start")]
    public async Task<IActionResult> StartWorkout(
        [FromBody] StartWorkoutRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        if (request.WorkoutId <= 0)
            return BadRequest("Некорректная тренировка.");

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (await _context.LockWorkoutAsync(request.WorkoutId, userId) == null)
            return NotFound("Тренировка не найдена.");

        var existing = await _context.WorkoutSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.WorkoutId == request.WorkoutId);

        if (existing != null)
        {
            return Conflict(new
            {
                Message = existing.Status == "Completed"
                    ? "Тренировка уже завершена."
                    : "Тренировка уже запущена.",
                Session = ToResponse(existing)
            });
        }

        var session = new WorkoutSession
        {
            WorkoutId = request.WorkoutId,
            StartedAtUtc = DateTime.UtcNow,
            CompletedAtUtc = null,
            Status = "InProgress"
        };

        _context.WorkoutSessions.Add(session);

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Conflict("Сессия этой тренировки уже существует.");
        }

        return Ok(ToResponse(session));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetSession(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var session = await _context.WorkoutSessions
            .AsNoTracking()
            .Where(s =>
                s.Id == id &&
                _context.Workouts.Any(workout => workout.Id == s.WorkoutId &&
                    _context.WorkoutPrograms.Any(program => program.Id == workout.WorkoutProgramId && program.UserId == userId)))
            .Select(s => new
            {
                s.Id,
                s.WorkoutId,
                s.StartedAtUtc,
                s.CompletedAtUtc,
                s.Status,
                s.CompletionMode
            })
            .FirstOrDefaultAsync();

        if (session == null)
            return NotFound("Сессия не найдена.");

        var results = await _context.WorkoutResults
            .AsNoTracking()
            .Where(r => r.WorkoutSessionId == id)
            .OrderBy(r => r.ExerciseId)
            .Select(r => new
            {
                r.Id,
                r.ExerciseId,
                r.Sets,
                r.Repetitions,
                r.Weight,
                r.DurationSeconds
            })
            .ToListAsync();

        var resultIds = results.Select(r => r.Id).ToArray();

        var sets = await _context.WorkoutSets
            .AsNoTracking()
            .Where(s => resultIds.Contains(s.WorkoutResultId))
            .OrderBy(s => s.WorkoutResultId)
            .ThenBy(s => s.SetNumber)
            .Select(s => new
            {
                s.Id,
                s.WorkoutResultId,
                s.SetNumber,
                s.Repetitions,
                s.Weight,
                s.DurationSeconds,
                s.IsCompleted
            })
            .ToListAsync();

        return Ok(new
        {
            Session = session,
            Results = results.Select(r => new
            {
                r.Id,
                r.ExerciseId,
                r.Sets,
                r.Repetitions,
                r.Weight,
                r.DurationSeconds,
                WorkoutSets = sets
                    .Where(s => s.WorkoutResultId == r.Id)
                    .ToList()
            })
        });
    }

    [HttpGet("workout/{workoutId:int}")]
    public async Task<IActionResult> GetSessionByWorkout(
        int workoutId)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var workoutExists = await _context.Workouts
            .AsNoTracking()
            .AnyAsync(w =>
                w.Id == workoutId &&
                _context.WorkoutPrograms.Any(program => program.Id == w.WorkoutProgramId && program.UserId == userId));

        if (!workoutExists)
            return NotFound("Тренировка не найдена.");

        var session = await _context.WorkoutSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.WorkoutId == workoutId);

        if (session == null)
        {
            return Ok(new
            {
                WorkoutId = workoutId,
                Status = "NotStarted"
            });
        }

        return Ok(ToResponse(session));
    }

    [HttpPost("{id:int}/results")]
    public Task<IActionResult> CreateExerciseResult(int id, [FromBody] SaveExerciseResultRequest request) =>
        SaveExerciseResult(id, request, create: true);

    [HttpPut("{id:int}/results/{exerciseId:int}")]
    public async Task<IActionResult> UpdateExerciseResult(int id, int exerciseId,
        [FromBody] SaveExerciseResultRequest request)
    {
        if (CurrentUserId == null) return Unauthorized();
        if (exerciseId != request.ExerciseId)
            return BadRequest("ExerciseId в URL и теле запроса должны совпадать.");
        return await SaveExerciseResult(id, request, create: false);
    }

    private async Task<IActionResult> SaveExerciseResult(int id, SaveExerciseResultRequest request, bool create)
    {
        var userId = CurrentUserId;
        if (userId == null) return Unauthorized();
        var error = ValidateSets(request);
        if (error != null) return BadRequest(error);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var session = await _context.LockSessionAsync(id, userId);
        if (session == null) return NotFound("Сессия не найдена.");
        if (session.Status != "InProgress" || session.PausedAtUtc != null)
            return Conflict("Подходы доступны только во время активной, не приостановленной тренировки.");

        if (!await IsPlannedExerciseAsync(session.WorkoutId, request.ExerciseId))
            return create
                ? BadRequest("Упражнение отсутствует в плане тренировки.")
                : Conflict("Упражнение больше не находится в плане тренировки.");

        var result = await _context.WorkoutResults.SingleOrDefaultAsync(r =>
            r.WorkoutSessionId == id && r.ExerciseId == request.ExerciseId);
        if (create && result != null)
            return Conflict("Результат упражнения уже существует. Используйте PUT.");
        if (!create && result == null)
            return NotFound("Результат упражнения не найден.");

        try
        {
            if (result == null)
            {
                result = new WorkoutResult
                {
                    WorkoutId = session.WorkoutId, WorkoutSessionId = session.Id, ExerciseId = request.ExerciseId
                };
                _context.WorkoutResults.Add(result);
                await _context.SaveChangesAsync();
            }

            var sets = BuildSets(result.Id, request.Sets);
            if (!create) await ReplaceSets(result.Id, sets);
            _context.WorkoutSets.AddRange(sets);
            result.UpdateTotals(sets);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (create && ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Conflict("Результат упражнения уже существует.");
        }

        return Ok(new
        {
            result.Id, result.WorkoutId, result.WorkoutSessionId, result.ExerciseId,
            result.Sets, result.Repetitions, result.Weight, result.DurationSeconds
        });
    }

    private async Task ReplaceSets(int resultId, List<WorkoutSet> sets)
    {
        var old = await _context.WorkoutSets.Where(s => s.WorkoutResultId == resultId)
            .ToDictionaryAsync(s => s.SetNumber);
        foreach (var set in sets)
        {
            if (set.RepsInReserve == null && old.TryGetValue(set.SetNumber, out var previous) &&
                previous.Repetitions == set.Repetitions && previous.Weight == set.Weight &&
                previous.IsCompleted == set.IsCompleted)
                set.RepsInReserve = previous.RepsInReserve;
        }

        _context.WorkoutSets.RemoveRange(old.Values);
        await _context.SaveChangesAsync();
    }

    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> CompleteWorkout(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var session = await _context.LockSessionAsync(id, userId);

        if (session == null)
            return NotFound("Сессия не найдена.");

        if (session.Status != "InProgress" || session.PausedAtUtc != null)
        {
            return Conflict("Нельзя завершить приостановленную или уже завершённую тренировку.");
        }

        session.RestStartedAtUtc = null;
        session.RestDurationSeconds = null;
        session.Status = "Completed";
        session.CompletedAtUtc = DateTime.UtcNow;
        session.CompletionMode = "Detailed";

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(ToResponse(session));
    }
}
