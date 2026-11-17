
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
        bool IsCompleted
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

        if (request.Sets.Any(s => s.SetNumber <= 0))
            return "Номер подхода должен быть больше нуля.";

        if (request.Sets.Any(s => s.Repetitions < 0))
            return "Количество повторений не может быть отрицательным.";

        if (request.Sets.Any(s => s.Weight < 0))
            return "Вес не может быть отрицательным.";

        if (request.Sets.Any(s => s.DurationSeconds < 0))
            return "Длительность не может быть отрицательной.";

        if (request.Sets.Select(s => s.SetNumber).Distinct().Count()
            != request.Sets.Count)
        {
            return "Номера подходов не должны повторяться.";
        }

        return null;
    }

    private async Task<bool> LockWorkoutAsync(
        int workoutId,
        string userId)
    {
        var workouts = await _context.Workouts
            .FromSqlInterpolated($"""
                SELECT w.*
                FROM "Workouts" AS w
                INNER JOIN "WorkoutPrograms" AS p
                    ON p."Id" = w."WorkoutProgramId"
                WHERE w."Id" = {workoutId}
                  AND p."UserId" = {userId}
                FOR UPDATE OF w
                """)
            .AsNoTracking()
            .ToListAsync();

        return workouts.Count > 0;
    }

    // Внутри транзакции блокируем сначала Workout,
    // затем WorkoutSession.
    private async Task<WorkoutSession?> LockSessionAsync(
        int sessionId,
        string userId)
    {
        var sessionInfo = await _context.WorkoutSessions
            .AsNoTracking()
            .Where(s =>
                s.Id == sessionId &&
                s.Workout.WorkoutProgram.UserId == userId)
            .Select(s => new
            {
                s.WorkoutId
            })
            .FirstOrDefaultAsync();

        if (sessionInfo == null)
            return null;

        if (!await LockWorkoutAsync(
            sessionInfo.WorkoutId,
            userId))
        {
            return null;
        }

        var sessions = await _context.WorkoutSessions
            .FromSqlInterpolated($"""
                SELECT s.*
                FROM "WorkoutSessions" AS s
                WHERE s."Id" = {sessionId}
                  AND s."WorkoutId" = {sessionInfo.WorkoutId}
                FOR UPDATE OF s
                """)
            .ToListAsync();

        return sessions.FirstOrDefault();
    }

    private static void UpdateAggregates(
        WorkoutResult result,
        IReadOnlyCollection<SaveWorkoutSetRequest> sets)
    {
        var completed = sets
            .Where(s => s.IsCompleted)
            .ToList();

        result.Sets = completed.Count;

        result.Repetitions = completed.Sum(s => s.Repetitions);

        result.Weight = completed
            .Where(s => s.Weight.HasValue)
            .Select(s => s.Weight!.Value)
            .DefaultIfEmpty(0m)
            .Max();

        result.DurationSeconds = completed
            .Sum(s => s.DurationSeconds ?? 0);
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
            IsCompleted = s.IsCompleted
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

    // POST /api/workout-sessions/start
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

        if (!await LockWorkoutAsync(request.WorkoutId, userId))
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

    // GET /api/workout-sessions/{id}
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
                s.Workout.WorkoutProgram.UserId == userId)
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

    // GET /api/workout-sessions/workout/{workoutId}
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
                w.WorkoutProgram.UserId == userId);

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

    // POST /api/workout-sessions/{id}/results
    [HttpPost("{id:int}/results")]
    public async Task<IActionResult> CreateExerciseResult(
        int id,
        [FromBody] SaveExerciseResultRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var error = ValidateSets(request);

        if (error != null)
            return BadRequest(error);

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var session = await LockSessionAsync(id, userId);

        if (session == null)
            return NotFound("Сессия не найдена.");

        if (session.Status != "InProgress")
        {
            return Conflict(
                "Результаты завершённой тренировки нельзя изменять.");
        }

        if (!await IsPlannedExerciseAsync(
            session.WorkoutId,
            request.ExerciseId))
        {
            return BadRequest(
                "Упражнение отсутствует в плане тренировки.");
        }

        var exists = await _context.WorkoutResults.AnyAsync(r =>
            r.WorkoutSessionId == id &&
            r.ExerciseId == request.ExerciseId);

        if (exists)
        {
            return Conflict(
                "Результат упражнения уже существует. Используйте PUT.");
        }

        var result = new WorkoutResult
        {
            WorkoutId = session.WorkoutId,
            WorkoutSessionId = session.Id,
            ExerciseId = request.ExerciseId
        };

        UpdateAggregates(result, request.Sets);

        _context.WorkoutResults.Add(result);

        try
        {
            await _context.SaveChangesAsync();

            var sets = BuildSets(result.Id, request.Sets);

            _context.WorkoutSets.AddRange(sets);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException pg &&
                  pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Conflict(
                "Результат упражнения уже существует.");
        }

        return Ok(new
        {
            result.Id,
            result.WorkoutId,
            result.WorkoutSessionId,
            result.ExerciseId,
            result.Sets,
            result.Repetitions,
            result.Weight,
            result.DurationSeconds
        });
    }

    // PUT /api/workout-sessions/{id}/results/{exerciseId}
    [HttpPut("{id:int}/results/{exerciseId:int}")]
    public async Task<IActionResult> UpdateExerciseResult(
        int id,
        int exerciseId,
        [FromBody] SaveExerciseResultRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        if (exerciseId != request.ExerciseId)
        {
            return BadRequest(
                "ExerciseId в URL и теле запроса должны совпадать.");
        }

        var error = ValidateSets(request);

        if (error != null)
            return BadRequest(error);

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var session = await LockSessionAsync(id, userId);

        if (session == null)
            return NotFound("Сессия не найдена.");

        if (session.Status != "InProgress")
        {
            return Conflict(
                "Результаты завершённой тренировки нельзя изменять.");
        }

        if (!await IsPlannedExerciseAsync(
            session.WorkoutId,
            exerciseId))
        {
            return Conflict(
                "Упражнение больше не находится в плане тренировки.");
        }

        var result = await _context.WorkoutResults
            .FirstOrDefaultAsync(r =>
                r.WorkoutSessionId == id &&
                r.ExerciseId == exerciseId);

        if (result == null)
            return NotFound("Результат упражнения не найден.");

        var oldSets = await _context.WorkoutSets
            .Where(s => s.WorkoutResultId == result.Id)
            .ToListAsync();

        _context.WorkoutSets.RemoveRange(oldSets);

        // Удаляем старые подходы внутри транзакции,
        // чтобы не конфликтовать с уникальным индексом
        // (WorkoutResultId, SetNumber).
        await _context.SaveChangesAsync();

        UpdateAggregates(result, request.Sets);

        var newSets = BuildSets(result.Id, request.Sets);

        _context.WorkoutSets.AddRange(newSets);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            result.Id,
            result.WorkoutId,
            result.WorkoutSessionId,
            result.ExerciseId,
            result.Sets,
            result.Repetitions,
            result.Weight,
            result.DurationSeconds
        });
    }

    // POST /api/workout-sessions/{id}/complete
    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> CompleteWorkout(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var session = await LockSessionAsync(id, userId);

        if (session == null)
            return NotFound("Сессия не найдена.");

        if (session.Status != "InProgress")
        {
            return Conflict(
                "Тренировка уже завершена.");
        }

        session.Status = "Completed";
        session.CompletedAtUtc = DateTime.UtcNow;
        session.CompletionMode = "Detailed";

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(ToResponse(session));
    }
}
