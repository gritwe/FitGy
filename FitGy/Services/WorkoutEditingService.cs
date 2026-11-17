using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

/// <summary>Чтение и безопасное редактирование запланированных тренировок.</summary>
public sealed class WorkoutEditingService(FitGyDbContext db)
{
    public sealed record ExerciseCard(int PlanId, int ExerciseId, string Name, int Order,
        int Sets, int Repetitions, decimal? Weight, int RestSeconds, bool IsWarmup, string? Notes);
    public sealed record WorkoutCard(int Id, int WorkoutProgramId, DateOnly Date, int DurationMinutes,
        int SequenceNumber, string Status, string? SessionStatus, IReadOnlyList<ExerciseCard> Exercises);
    public sealed record Alternative(int ExerciseId, string Name, string DifficultyLevel,
        bool IsBodyweight, int SharedPrimaryMuscles, int SharedSecondaryMuscles);
    public sealed record ChangeExerciseRequest(int ExerciseId);
    public sealed record ChangeLoadRequest(int Sets, int Repetitions, decimal? Weight,
        int RestSeconds, bool IsWarmup, string? Notes);
    public sealed record RescheduleRequest(DateOnly Date);

    public sealed class EditError(int statusCode, string message) : Exception(message)
    {
        public int StatusCode { get; } = statusCode;
    }

    private static EditError NotFound() => new(404, "Тренировка или упражнение не найдены.");
    private static EditError Conflict(string message) => new(409, message);
    private static EditError Invalid(string message) => new(400, message);

    public async Task<WorkoutCard> GetCardAsync(string userId, int workoutId, CancellationToken ct)
    {
        var workout = await db.Workouts.AsNoTracking()
            .Where(w => w.Id == workoutId && w.WorkoutProgram.UserId == userId)
            .Select(w => new { w.Id, w.WorkoutProgramId, w.Date, w.DurationMinutes, w.SequenceNumber, w.Status })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var sessionStatus = await db.WorkoutSessions.AsNoTracking()
            .Where(s => s.WorkoutId == workoutId).Select(s => s.Status)
            .SingleOrDefaultAsync(ct);
        var exercises = await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.WorkoutId == workoutId)
            .OrderBy(p => p.Order).ThenBy(p => p.Id)
            .Select(p => new ExerciseCard(p.Id, p.ExerciseId, p.Exercise.Name, p.Order,
                p.Sets, p.Repetitions, p.Weight, p.RestSeconds, p.IsWarmup, p.Notes))
            .ToListAsync(ct);
        return new WorkoutCard(workout.Id, workout.WorkoutProgramId, workout.Date,
            workout.DurationMinutes, workout.SequenceNumber, workout.Status, sessionStatus, exercises);
    }

    public async Task<IReadOnlyList<Alternative>> GetAlternativesAsync(
        string userId, int workoutId, int planId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50) throw Invalid("limit должен быть от 1 до 50.");
        var plan = await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.Id == planId && p.WorkoutId == workoutId && p.Workout.WorkoutProgram.UserId == userId)
            .Select(p => new { p.ExerciseId })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var current = await db.Exercises.AsNoTracking()
            .Where(e => e.Id == plan.ExerciseId)
            .Select(e => new { e.DifficultyLevel, Primary = e.ExerciseMuscles.Where(m => m.IsPrimary).Select(m => m.MuscleId).ToArray(),
                Secondary = e.ExerciseMuscles.Where(m => !m.IsPrimary).Select(m => m.MuscleId).ToArray() })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var primary = current.Primary.ToHashSet();
        var secondary = current.Secondary.ToHashSet();
        var occupied = (await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.WorkoutId == workoutId).Select(p => p.ExerciseId).ToListAsync(ct)).ToHashSet();
        var settings = await db.TrainingSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId, ct);
        if (settings is null) throw Conflict("Для подбора альтернатив заполните анкету тренировок.");
        if (settings.Restrictions is { Length: > 0 })
            throw Conflict("Автоматический подбор при ограничениях здоровья недоступен без разметки противопоказаний.");
        var allowed = (settings.EquipmentIds ?? []).ToHashSet();
        var exercises = await db.Exercises.AsNoTracking()
            .Where(e => e.Status.ToLower() == "active" && !occupied.Contains(e.Id))
            .Select(e => new
            {
                e.Id, e.Name, e.DifficultyLevel, e.IsBodyweight,
                MuscleIds = e.ExerciseMuscles.Select(m => new { m.MuscleId, m.IsPrimary }).ToArray(),
                EquipmentIds = e.ExerciseEquipments.Select(eq => eq.EquipmentId).ToArray()
            }).ToListAsync(ct);
        return exercises
            .Where(e => e.EquipmentIds.All(allowed.Contains) && (allowed.Count != 0 || e.IsBodyweight))
            .Select(e => new Alternative(e.Id, e.Name, e.DifficultyLevel, e.IsBodyweight,
                e.MuscleIds.Count(m => m.IsPrimary && primary.Contains(m.MuscleId)),
                e.MuscleIds.Count(m => !m.IsPrimary && secondary.Contains(m.MuscleId))))
            .Where(e => e.SharedPrimaryMuscles > 0)
            .OrderByDescending(e => e.SharedPrimaryMuscles)
            .ThenByDescending(e => e.SharedSecondaryMuscles)
            .ThenBy(e => e.DifficultyLevel == current.DifficultyLevel ? 0 : 1)
            .ThenBy(e => e.ExerciseId)
            .Take(limit).ToArray();
    }

    private async Task<Workout> LockEditableWorkoutAsync(string userId, int workoutId, CancellationToken ct)
    {
        // FOR UPDATE сериализует изменения одного Workout; все операции этого сервиса используют тот же порядок блокировок.
        var rows = await db.Workouts.FromSqlInterpolated($"""
            SELECT w.* FROM "Workouts" AS w
            INNER JOIN "WorkoutPrograms" AS p ON p."Id" = w."WorkoutProgramId"
            WHERE w."Id" = {workoutId} AND p."UserId" = {userId}
            FOR UPDATE OF w
            """).ToListAsync(ct);
        var workout = rows.SingleOrDefault() ?? throw NotFound();
        if (await db.WorkoutSessions.AnyAsync(s => s.WorkoutId == workoutId, ct) ||
            await db.WorkoutResults.AnyAsync(r => r.WorkoutId == workoutId, ct))
            throw Conflict("Нельзя редактировать тренировку после начала выполнения или сохранения результатов.");
        return workout;
    }

    public async Task<WorkoutCard> ChangeLoadAsync(string userId, int workoutId, int planId,
        ChangeLoadRequest request, CancellationToken ct)
    {
        if (request is null) throw Invalid("Тело запроса обязательно.");
        if (request.Sets is < 1 or > 20 || request.Repetitions is < 0 or > 1000 ||
            request.Weight is < 0 or > 999999.99m || request.RestSeconds is < 0 or > 3600 ||
            request.Notes?.Length > 1000)
            throw Invalid("Некорректные подходы, повторения, вес, отдых или примечание.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEditableWorkoutAsync(userId, workoutId, ct);
        var plan = await db.PlanWorkouts.SingleOrDefaultAsync(p => p.Id == planId && p.WorkoutId == workoutId, ct)
            ?? throw NotFound();
        plan.Sets = request.Sets;
        plan.Repetitions = request.Repetitions;
        plan.Weight = request.Weight;
        plan.RestSeconds = request.RestSeconds;
        plan.IsWarmup = request.IsWarmup;
        plan.Notes = request.Notes?.Trim();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> ReplaceExerciseAsync(string userId, int workoutId, int planId,
        ChangeExerciseRequest request, CancellationToken ct)
    {
        if (request is null || request.ExerciseId <= 0) throw Invalid("Укажите exerciseId.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEditableWorkoutAsync(userId, workoutId, ct);
        var plan = await db.PlanWorkouts.SingleOrDefaultAsync(p => p.Id == planId && p.WorkoutId == workoutId, ct)
            ?? throw NotFound();
        if (plan.ExerciseId == request.ExerciseId)
            throw Conflict("Выбрано уже запланированное упражнение.");
        if (await db.PlanWorkouts.AnyAsync(p => p.WorkoutId == workoutId && p.ExerciseId == request.ExerciseId, ct))
            throw Conflict("Такое упражнение уже есть в тренировке.");

        // Предлагаемые альтернативы ограничены общими основными мышцами и оборудованием.
        var alternatives = await GetAlternativesAsync(userId, workoutId, planId, 50, ct);
        if (!alternatives.Any(e => e.ExerciseId == request.ExerciseId))
            throw Conflict("Упражнение недоступно как совместимая альтернатива. Проверьте мышцы, инвентарь и анкету.");
        plan.ExerciseId = request.ExerciseId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> RescheduleAsync(string userId, int workoutId,
        RescheduleRequest request, CancellationToken ct)
    {
        if (request is null || request.Date == default) throw Invalid("Укажите дату в формате yyyy-MM-dd.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Блокируем программу, чтобы переносы разных занятий не заняли один день.
        var programs = await db.WorkoutPrograms.FromSqlInterpolated($"""
            SELECT * FROM "WorkoutPrograms" WHERE "Id" =
            (SELECT "WorkoutProgramId" FROM "Workouts" WHERE "Id" = {workoutId})
            AND "UserId" = {userId} FOR UPDATE
            """).ToListAsync(ct);
        var program = programs.SingleOrDefault() ?? throw NotFound();
        var workout = await LockEditableWorkoutAsync(userId, workoutId, ct);
        if (request.Date < program.StartDate || request.Date > program.EndDate)
            throw Invalid("Дата должна находиться в пределах программы.");
        if (request.Date == workout.Date)
            throw Conflict("Тренировка уже запланирована на эту дату.");
        if (await db.Workouts.AnyAsync(w => w.WorkoutProgramId == program.Id &&
            w.Id != workoutId && w.Date == request.Date, ct))
            throw Conflict("На выбранную дату уже запланирована тренировка. Выберите день отдыха.");
        workout.Date = request.Date;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }
}
