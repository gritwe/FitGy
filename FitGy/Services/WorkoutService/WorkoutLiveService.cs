using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FitGy.Services;

public sealed class WorkoutLiveService(FitGyDbContext db)
{
    public sealed class LiveException(int status, string message) : Exception(message)
    {
        public int Status { get; } = status;
    }

    public sealed record SetInput(int Repetitions, decimal? Weight, int? DurationSeconds, bool IsCompleted,
        int? RepsInReserve = null);
    public sealed record RestInput(int DurationSeconds);
    public sealed record ReplacementInput(int PlanId, int NewExerciseId);
    public sealed record FinishInput(int? Rating, string? Feedback);

    private static LiveException Invalid(string message) => new(400, message);
    private static LiveException Conflict(string message) => new(409, message);
    private static LiveException NotFound() => new(404, "Сессия или тренировка не найдена.");
    private static DateTime Now => DateTime.UtcNow;

    private static void EnsureActive(WorkoutSession session)
    {
        if (session.Status != "InProgress" || session.CompletionMode != null)
            throw Conflict("Сессия уже завершена.");
    }

    private static void EnsureRunning(WorkoutSession session)
    {
        EnsureActive(session);
        if (session.PausedAtUtc != null)
            throw Conflict("Сначала возобновите тренировку.");
    }

    private static int ElapsedSeconds(DateTime start, DateTime end) =>
        (int)Math.Max(0, Math.Floor((end - start).TotalSeconds));

    private static int ActiveSeconds(WorkoutSession s, DateTime now)
    {
        var end = s.CompletedAtUtc ?? s.PausedAtUtc ?? now;
        return Math.Max(0, ElapsedSeconds(s.StartedAtUtc, end) - s.TotalPausedSeconds);
    }

    private static object Summary(WorkoutSession s, DateTime now) => new
    {
        s.Id, s.WorkoutId, s.Status, s.CompletionMode,
        s.StartedAtUtc, s.CompletedAtUtc, s.PausedAtUtc,
        s.TotalPausedSeconds, ActiveSeconds = ActiveSeconds(s, now),
        s.RestStartedAtUtc, s.RestDurationSeconds,
        RestRemainingSeconds = s.RestStartedAtUtc.HasValue && s.RestDurationSeconds.HasValue
            ? Math.Max(0, s.RestDurationSeconds.Value - ElapsedSeconds(s.RestStartedAtUtc.Value, now))
            : (int?)null,
        s.Rating, s.Feedback
    };

    public async Task<object> GetWorkoutState(string userId, int workoutId, CancellationToken ct)
    {
        var workout = await db.WorkoutsForUser(userId).AsNoTracking()
            .Where(w => w.Id == workoutId)
            .Select(w => new { w.Id, w.Title, w.Date, w.DurationMinutes, w.Status })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var planned = await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.WorkoutId == workoutId)
            .OrderBy(p => p.Order).ThenBy(p => p.Id)
            .Select(p => new { p.Id, p.ExerciseId, ExerciseName = db.Exercises.Where(e => e.Id == p.ExerciseId).Select(e => e.Name).First(),
                p.Sets, p.Repetitions, p.RepetitionsMax, p.RepsInReserve, p.Weight, p.RestSeconds,
                p.IsWarmup, p.Order, p.Notes })
            .ToListAsync(ct);
        var session = await db.WorkoutSessions.AsNoTracking()
            .SingleOrDefaultAsync(s => s.WorkoutId == workoutId, ct);
        var sessionId = session?.Id;
        var results = await db.WorkoutResults.AsNoTracking()
            .Where(r => r.WorkoutId == workoutId && r.WorkoutSessionId == sessionId)
            .OrderBy(r => r.ExerciseId)
            .Select(r => new { r.Id, r.ExerciseId, ExerciseName = db.Exercises.Where(e => e.Id == r.ExerciseId).Select(e => e.Name).First(),
                r.Sets, r.Repetitions, r.Weight, r.DurationSeconds })
            .ToListAsync(ct);
        var ids = results.Select(r => r.Id).ToArray();
        var sets = await db.WorkoutSets.AsNoTracking()
            .Where(s => sessionId != null && ids.Contains(s.WorkoutResultId))
            .OrderBy(s => s.SetNumber)
            .Select(s => new { s.Id, s.WorkoutResultId, s.SetNumber,
                s.Repetitions, s.RepsInReserve, s.Weight, s.DurationSeconds, s.IsCompleted })
            .ToListAsync(ct);
        return new
        {
            Workout = (object)workout,
            Session = session is null ? null : Summary(session, Now),
            Planned = (object)planned,
            Results = (object)results.Select(r => new
            {
                r.Id, r.ExerciseId, r.ExerciseName, r.Sets, r.Repetitions, r.Weight, r.DurationSeconds,
                WorkoutSets = sets.Where(s => s.WorkoutResultId == r.Id).ToArray()
            }).ToArray()
        };
    }

    public async Task<object> StartOrRestore(string userId, int workoutId, CancellationToken ct)
    {
        if (workoutId <= 0) throw Invalid("Некорректный workoutId.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockWorkoutAsync(workoutId, userId, ct) == null) throw NotFound();
        var session = await db.WorkoutSessions.SingleOrDefaultAsync(s => s.WorkoutId == workoutId, ct);
        if (session != null)
        {
            EnsureActive(session);
            await tx.CommitAsync(ct);
            return Summary(session, Now);
        }
        if (await db.WorkoutResults.AnyAsync(r => r.WorkoutId == workoutId, ct))
            throw Conflict("Для тренировки уже существуют исторические результаты.");
        if (!await db.PlanWorkouts.AnyAsync(p => p.WorkoutId == workoutId, ct))
            throw Conflict("В тренировке отсутствуют запланированные упражнения.");
        session = new WorkoutSession { WorkoutId = workoutId, StartedAtUtc = Now,
            Status = "InProgress", CompletionMode = null };
        db.WorkoutSessions.Add(session);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
                                          pg.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw Conflict("Тренировочная сессия уже существует."); }
        return Summary(session, Now);
    }

    public async Task<object> Pause(string userId, int sessionId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureRunning(s);
        s.PausedAtUtc = Now;
        s.RestStartedAtUtc = null;
        s.RestDurationSeconds = null;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Summary(s, Now);
    }

    public async Task<object> Resume(string userId, int sessionId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureActive(s);
        if (s.PausedAtUtc is null) throw Conflict("Тренировка не на паузе.");
        s.TotalPausedSeconds += ElapsedSeconds(s.PausedAtUtc.Value, Now);
        s.PausedAtUtc = null;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Summary(s, Now);
    }

    public async Task<object> StartRest(string userId, int sessionId, RestInput input, CancellationToken ct)
    {
        if (input is null || input.DurationSeconds is < 0 or > 3600)
            throw Invalid("Время отдыха должно быть от 0 до 3600 секунд.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureRunning(s);
        var now = Now;
        if (s.RestStartedAtUtc is { } started && s.RestDurationSeconds is { } duration &&
            ElapsedSeconds(started, now) < duration)
            throw Conflict("Таймер отдыха уже запущен.");
        s.RestStartedAtUtc = now;
        s.RestDurationSeconds = input.DurationSeconds;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Summary(s, Now);
    }

    public async Task<object> StopRest(string userId, int sessionId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureRunning(s);
        if (s.RestStartedAtUtc is null) throw Conflict("Таймер отдыха не запущен.");
        s.RestStartedAtUtc = null;
        s.RestDurationSeconds = null;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Summary(s, Now);
    }

    public async Task<object> UpsertSet(string userId, int sessionId, int exerciseId,
        int setNumber, SetInput input, CancellationToken ct)
    {
        if (exerciseId <= 0 || setNumber is < 1 or > 100 || input is null ||
            input.Repetitions is < 0 or > 1000 || input.Weight is < 0 or > 999999.99m ||
            input.DurationSeconds is < 0 or > 86400 || input.RepsInReserve is < 0 or > 20)
            throw Invalid("Некорректные параметры подхода.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureRunning(s);
        if (!await db.PlanWorkouts.AnyAsync(p => p.WorkoutId == s.WorkoutId && p.ExerciseId == exerciseId, ct))
            throw Invalid("Упражнение отсутствует в плане.");
        var result = await db.WorkoutResults.SingleOrDefaultAsync(r =>
            r.WorkoutSessionId == s.Id && r.ExerciseId == exerciseId, ct);
        if (result is null)
        {
            result = new WorkoutResult { WorkoutId = s.WorkoutId,
                WorkoutSessionId = s.Id, ExerciseId = exerciseId };
            db.WorkoutResults.Add(result);
            await db.SaveChangesAsync(ct);
        }
        var set = await db.WorkoutSets.SingleOrDefaultAsync(x =>
            x.WorkoutResultId == result.Id && x.SetNumber == setNumber, ct);
        if (set is null)
        {
            set = new WorkoutSet { WorkoutResultId = result.Id, SetNumber = setNumber };
            db.WorkoutSets.Add(set);
        }
        set.Repetitions = input.Repetitions;
        set.RepsInReserve = input.RepsInReserve;
        set.Weight = input.Weight;
        set.DurationSeconds = input.DurationSeconds;
        set.IsCompleted = input.IsCompleted;
        await db.SaveChangesAsync(ct);
        var all = await db.WorkoutSets.AsNoTracking().Where(x => x.WorkoutResultId == result.Id && x.IsCompleted)
            .ToListAsync(ct);
        result.UpdateTotals(all);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { result.Id, result.ExerciseId, result.Sets, result.Repetitions,
            result.Weight, result.DurationSeconds, set.RepsInReserve, UpdatedSetNumber = setNumber };
    }

    public async Task<object> ReplaceExercise(string userId, int sessionId, ReplacementInput input, CancellationToken ct)
    {
        if (input is null || input.PlanId <= 0 || input.NewExerciseId <= 0)
            throw Invalid("Укажите planId и newExerciseId.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureRunning(s);
        var plan = await db.PlanWorkouts.SingleOrDefaultAsync(p =>
            p.Id == input.PlanId && p.WorkoutId == s.WorkoutId, ct) ?? throw NotFound();
        if (plan.ExerciseId == input.NewExerciseId) throw Conflict("Это упражнение уже выбрано.");
        if (await db.WorkoutResults.AnyAsync(r =>
            r.WorkoutId == s.WorkoutId && r.ExerciseId == plan.ExerciseId, ct))
            throw Conflict("Нельзя заменить упражнение, по которому уже есть подходы.");
        if (await db.PlanWorkouts.AnyAsync(p =>
            p.WorkoutId == s.WorkoutId && p.ExerciseId == input.NewExerciseId, ct))
            throw Conflict("Новое упражнение уже есть в плане.");
        var settings = await db.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct) ??
            throw Conflict("Заполните анкету тренировок.");
        HashSet<string> exclusions;
        try { exclusions = await WorkoutEditingService.ReadMatchingExclusionsAsync(db, settings, ct); }
        catch (GenerationException error) { throw Conflict(error.Message); }
        var oldPrimary = await db.ExerciseMuscles.AsNoTracking()
            .Where(x => x.ExerciseId == plan.ExerciseId && x.IsPrimary)
            .Select(x => x.MuscleId).ToListAsync(ct);
        if (oldPrimary.Count == 0) throw Conflict("Исходное упражнение не размечено по мышцам.");
        var replacement = await db.Exercises.AsNoTracking()
            .Where(x => x.Id == input.NewExerciseId && x.Status.ToLower() == "active")
            .Select(x => new { x.Id, x.Name, x.IsBodyweight,
                Primary = db.ExerciseMuscles.Where(link => link.ExerciseId == x.Id).Where(m => m.IsPrimary).Select(m => m.MuscleId).ToArray(),
                Equipment = db.ExerciseEquipments.Where(link => link.ExerciseId == x.Id).Select(e => e.EquipmentId).ToArray() })
            .SingleOrDefaultAsync(ct);
        if (replacement is null || !replacement.Primary.Intersect(oldPrimary).Any())
            throw Conflict("Альтернатива должна задействовать ту же основную мышцу.");
        if (exclusions.Contains(ExerciseSelectionService.Normalize(replacement.Name)))
            throw Conflict("Упражнение исключено в анкете.");
        var allowed = (settings.EquipmentIds ?? []).ToHashSet();
        if (!replacement.Equipment.All(allowed.Contains) ||
            (replacement.Equipment.Length == 0 && !replacement.IsBodyweight))
            throw Conflict("Для выбранного упражнения недоступно оборудование.");
        plan.ExerciseId = replacement.Id;
        plan.Weight = null;
        plan.RepetitionsMax = null;
        plan.RepsInReserve = null;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { s.WorkoutId, input.PlanId, ExerciseId = replacement.Id };
    }

    public async Task<object> Finish(string userId, int sessionId, FinishInput input, CancellationToken ct)
    {
        if (input is null || input.Rating is < 1 or > 5 || input.Feedback?.Length > 1000)
            throw Invalid("Оценка должна быть от 1 до 5, отзыв — до 1000 символов.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var s = await db.LockSessionAsync(sessionId, userId, ct) ?? throw NotFound();
        EnsureRunning(s);
        s.Rating = input.Rating;
        s.Feedback = input.Feedback?.Trim();
        s.RestStartedAtUtc = null;
        s.RestDurationSeconds = null;
        s.Status = "Completed";
        s.CompletionMode = "Detailed";
        s.CompletedAtUtc = Now;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return Summary(s, Now);
    }
}
