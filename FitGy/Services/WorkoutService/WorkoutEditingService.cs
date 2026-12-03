using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutEditingService(FitGyDbContext db)
{
    public sealed record ExerciseCard(int PlanId, int ExerciseId, string Name, int Order,
        int Sets, int Repetitions, decimal? Weight, int RestSeconds, bool IsWarmup, string? Notes,
        string ExecutionTechnique, string[] Muscles, int? RepetitionsMax = null, int? RepsInReserve = null);
    public sealed record WorkoutCard(int Id, int WorkoutProgramId, DateOnly Date, int DurationMinutes,
        int SequenceNumber, string Status, string? SessionStatus, IReadOnlyList<ExerciseCard> Exercises,
        string? CompletionMode, bool HasResults, string? Name = null);
    public sealed record Alternative(int ExerciseId, string Name, string DifficultyLevel,
        bool IsBodyweight, int SharedPrimaryMuscles, int SharedSecondaryMuscles);
    public sealed record ChangeExerciseRequest(int ExerciseId);
    public sealed record ExerciseOrderRequest(int[] PlanIds);
    public sealed record ProgressionTargets(int? RepetitionsMax, int? RepsInReserve);
    public sealed record ChangeLoadRequest(int Sets, int Repetitions, decimal? Weight,
        int RestSeconds, bool IsWarmup, string? Notes, ProgressionTargets? Progression = null);
    public sealed record RescheduleRequest(DateOnly Date);
    public sealed record SkipRequest(bool Skipped);

    public sealed class EditError(int statusCode, string message) : Exception(message)
    {
        public int StatusCode { get; } = statusCode;
    }

    private static EditError NotFound() => new(404, "Тренировка или упражнение не найдены.");
    private static EditError Conflict(string message) => new(409, message);
    private static EditError Invalid(string message) => new(400, message);

    internal static async Task<HashSet<string>> ReadMatchingExclusionsAsync(FitGyDbContext db,
        TrainingSettings settings, CancellationToken ct)
    {
        var exclusions = ExerciseSelectionService.ReadExclusions(settings.Restrictions ?? []);
        if (exclusions.Count == 0) return exclusions;
        var names = await db.Exercises.AsNoTracking().Where(e => e.Status.ToLower() == "active")
            .Select(e => e.Name).ToListAsync(ct);
        if (exclusions.Except(names.Select(ExerciseSelectionService.Normalize)).Any())
            throw new GenerationException("Упражнение из списка исключений не найдено среди активных. Проверьте название в справочнике.");
        return exclusions;
    }

    public async Task<WorkoutCard> GetCardAsync(string userId, int workoutId, CancellationToken ct)
    {
        var workout = await db.WorkoutsForUser(userId).AsNoTracking()
            .Where(w => w.Id == workoutId)
            .Select(w => new { w.Id, w.WorkoutProgramId, w.Date, w.DurationMinutes, w.SequenceNumber, w.Status, w.Title })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var session = await db.WorkoutSessions.AsNoTracking()
            .Where(s => s.WorkoutId == workoutId).Select(s => new { s.Status, s.CompletionMode })
            .SingleOrDefaultAsync(ct);
        var hasResults = await db.WorkoutResults.AnyAsync(r => r.WorkoutId == workoutId, ct);
        var exercises = await (from plan in db.PlanWorkouts.AsNoTracking()
                               join exercise in db.Exercises on plan.ExerciseId equals exercise.Id
                               where plan.WorkoutId == workoutId
                               orderby plan.Order, plan.Id
                               select new ExerciseCard(plan.Id, plan.ExerciseId, exercise.Name, plan.Order,
                                   plan.Sets, plan.Repetitions, plan.Weight, plan.RestSeconds, plan.IsWarmup, plan.Notes,
                                   exercise.ExecutionTechnique,
                                   (from link in db.ExerciseMuscles
                                    join muscle in db.Muscles on link.MuscleId equals muscle.Id
                                    where link.ExerciseId == exercise.Id
                                    orderby link.IsPrimary descending, muscle.Name
                                    select muscle.Name).ToArray(), plan.RepetitionsMax, plan.RepsInReserve)).ToListAsync(ct);
        return new WorkoutCard(workout.Id, workout.WorkoutProgramId, workout.Date,
            workout.DurationMinutes, workout.SequenceNumber, workout.Status, session?.Status, exercises,
            session?.CompletionMode, hasResults, workout.Title);
    }

    public async Task<IReadOnlyList<Alternative>> GetAlternativesAsync(
        string userId, int workoutId, int planId, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 50) throw Invalid("limit должен быть от 1 до 50.");
        var userWorkoutIds = db.WorkoutsForUser(userId).Select(workout => workout.Id);
        var plan = await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.Id == planId && p.WorkoutId == workoutId && userWorkoutIds.Contains(p.WorkoutId))
            .Select(p => new { p.ExerciseId })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var current = await db.Exercises.AsNoTracking()
            .Where(e => e.Id == plan.ExerciseId)
            .Select(e => new
            {
                e.DifficultyLevel,
                Primary = db.ExerciseMuscles.Where(m => m.ExerciseId == e.Id && m.IsPrimary).Select(m => m.MuscleId).ToArray(),
                Secondary = db.ExerciseMuscles.Where(m => m.ExerciseId == e.Id && !m.IsPrimary).Select(m => m.MuscleId).ToArray()
            })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var primary = current.Primary.ToHashSet();
        var secondary = current.Secondary.ToHashSet();
        var occupied = (await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.WorkoutId == workoutId).Select(p => p.ExerciseId).ToListAsync(ct)).ToHashSet();
        var settings = await db.TrainingSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId, ct);
        if (settings is null) throw Conflict("Для подбора альтернатив заполните анкету тренировок.");
        HashSet<string> exclusions;
        try { exclusions = await ReadMatchingExclusionsAsync(db, settings, ct); }
        catch (GenerationException error) { throw Conflict(error.Message); }
        var allowed = (settings.EquipmentIds ?? []).ToHashSet();
        var exercises = await db.Exercises.AsNoTracking()
            .Where(e => e.Status.ToLower() == "active" && !occupied.Contains(e.Id))
            .Select(e => new
            {
                e.Id, e.Name, e.DifficultyLevel, e.IsBodyweight,
                MuscleIds = db.ExerciseMuscles.Where(m => m.ExerciseId == e.Id).Select(m => new { m.MuscleId, m.IsPrimary }).ToArray(),
                EquipmentIds = db.ExerciseEquipments.Where(link => link.ExerciseId == e.Id).Select(eq => eq.EquipmentId).ToArray()
            }).ToListAsync(ct);
        return exercises
            .Where(e => ExerciseSelectionService.HasEquipment(e.IsBodyweight, e.EquipmentIds, allowed) &&
                !exclusions.Contains(ExerciseSelectionService.Normalize(e.Name)))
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
        var workout = await db.LockWorkoutAsync(workoutId, userId, ct, tracked: true) ?? throw NotFound();
        if (await HasStartedAsync(db, workoutId, ct))
            throw Conflict("Нельзя редактировать тренировку после начала выполнения или сохранения результатов.");
        return workout;
    }

    internal static async Task<bool> HasStartedAsync(FitGyDbContext db, int workoutId, CancellationToken ct = default) =>
        await db.WorkoutSessions.AnyAsync(s => s.WorkoutId == workoutId, ct) ||
        await db.WorkoutResults.AnyAsync(r => r.WorkoutId == workoutId, ct);

    public async Task<WorkoutCard> SetSkippedAsync(string userId, int workoutId, bool skipped, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var workout = await LockEditableWorkoutAsync(userId, workoutId, ct);
        if (workout.Status is not ("Planned" or "Skipped"))
            throw Conflict("Изменение статуса доступно для запланированных и пропущенных тренировок.");
        workout.Status = skipped ? "Skipped" : "Planned";
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> ChangeLoadAsync(string userId, int workoutId, int planId,
        ChangeLoadRequest request, CancellationToken ct)
    {
        if (request is null) throw Invalid("Тело запроса обязательно.");
        if (request.Sets is < 1 or > 20 || request.Repetitions is < 0 or > 1000 ||
            request.Weight is < 0 or > 999999.99m || request.RestSeconds is < 0 or > 3600 ||
            request.Notes?.Length > 1000)
            throw Invalid("Некорректные подходы, повторения, вес, отдых или примечание.");
        if (request.Progression is { } targets &&
            (targets.RepetitionsMax < request.Repetitions || targets.RepetitionsMax > 1000 ||
             targets.RepsInReserve is < 0 or > 20))
            throw Invalid("Укажите верхнюю границу повторений от начального значения до 1000 и запас повторений от 0 до 20.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEditableWorkoutAsync(userId, workoutId, ct);
        var plan = await db.PlanWorkouts.SingleOrDefaultAsync(p => p.Id == planId && p.WorkoutId == workoutId, ct)
            ?? throw NotFound();
        if (request.Progression is { } progression)
        {
            plan.RepetitionsMax = progression.RepetitionsMax;
            plan.RepsInReserve = progression.RepsInReserve;
        }
        else if (plan.Repetitions != request.Repetitions)
        {
            plan.RepetitionsMax = null;
            plan.RepsInReserve = null;
        }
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

        var alternatives = await GetAlternativesAsync(userId, workoutId, planId, 50, ct);
        if (!alternatives.Any(e => e.ExerciseId == request.ExerciseId))
            throw Conflict("Упражнение недоступно как совместимая альтернатива. Проверьте мышцы, инвентарь и анкету.");
        plan.ExerciseId = request.ExerciseId;
        plan.Weight = null;
        plan.RepetitionsMax = null;
        plan.RepsInReserve = null;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> AddExerciseAsync(string userId, int workoutId, int exerciseId, CancellationToken ct)
    {
        if (exerciseId <= 0) throw Invalid("Выберите упражнение.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEditableWorkoutAsync(userId, workoutId, ct);
        var exercise = await db.Exercises.AsNoTracking().Where(e => e.Id == exerciseId && e.Status.ToLower() == "active")
            .Select(e => new { e.Name, e.IsBodyweight, EquipmentIds = db.ExerciseEquipments.Where(link => link.ExerciseId == e.Id).Select(link => link.EquipmentId).ToArray() })
            .SingleOrDefaultAsync(ct) ?? throw NotFound();
        var settings = await db.TrainingSettings.AsNoTracking().SingleOrDefaultAsync(s => s.UserId == userId, ct);
        if (settings != null)
        {
            var exclusions = ExerciseSelectionService.ReadExclusions(settings.Restrictions ?? [], requireAll: false);
            if (exclusions.Contains(ExerciseSelectionService.Normalize(exercise.Name)) ||
                !ExerciseSelectionService.HasEquipment(exercise.IsBodyweight, exercise.EquipmentIds, settings.EquipmentIds.ToHashSet()))
                throw Conflict("Упражнение исключено в анкете или требует недоступного инвентаря.");
        }
        var plans = db.PlanWorkouts.Where(p => p.WorkoutId == workoutId);
        if (await plans.AnyAsync(p => p.ExerciseId == exerciseId, ct))
            throw Conflict("Такое упражнение уже есть в тренировке.");
        var lastOrder = await plans.MaxAsync(p => (int?)p.Order, ct) ?? 0;
        if (lastOrder == int.MaxValue) throw Conflict("Порядок упражнений выходит за допустимый диапазон.");
        db.PlanWorkouts.Add(new PlanWorkout
        {
            WorkoutId = workoutId, ExerciseId = exerciseId, Order = lastOrder + 1, Sets = 3, Repetitions = 10
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> RemoveExerciseAsync(string userId, int workoutId, int planId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEditableWorkoutAsync(userId, workoutId, ct);
        var plans = db.PlanWorkouts.Where(p => p.WorkoutId == workoutId);
        var plan = await plans.SingleOrDefaultAsync(p => p.Id == planId, ct) ?? throw NotFound();
        if (!await plans.AnyAsync(p => p.Id != planId, ct))
            throw Conflict("В тренировке должно остаться хотя бы одно упражнение.");
        db.PlanWorkouts.Remove(plan);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> ReorderAsync(string userId, int workoutId, int[] planIds, CancellationToken ct)
    {
        if (planIds == null || planIds.Length == 0 || planIds.Distinct().Count() != planIds.Length)
            throw Invalid("Укажите порядок без повторяющихся упражнений.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockEditableWorkoutAsync(userId, workoutId, ct);
        var plans = await db.PlanWorkouts.Where(p => p.WorkoutId == workoutId).ToDictionaryAsync(p => p.Id, ct);
        if (plans.Count != planIds.Length || planIds.Any(id => !plans.ContainsKey(id)))
            throw Conflict("Список упражнений изменился. Обновите тренировку.");
        var offset = plans.Values.Max(p => p.Order);
        if (offset > int.MaxValue - planIds.Length)
            throw Conflict("Порядок упражнений выходит за допустимый диапазон.");
        for (var index = 0; index < planIds.Length; index++)
            plans[planIds[index]].Order = offset + index + 1;
        await db.SaveChangesAsync(ct);
        for (var index = 0; index < planIds.Length; index++)
            plans[planIds[index]].Order = index + 1;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<WorkoutCard> RescheduleAsync(string userId, int workoutId,
        RescheduleRequest request, CancellationToken ct)
    {
        if (request is null || request.Date == default) throw Invalid("Укажите дату в формате yyyy-MM-dd.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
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
        if (workout.Status == "Skipped") workout.Status = "Planned";
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetCardAsync(userId, workoutId, ct);
    }

    public async Task<object?> PreparationAsync(string userId, int workoutId, CancellationToken ct)
    {
        var workout = await db.WorkoutsForUser(userId).AsNoTracking()
            .Where(w => w.Id == workoutId)
            .Select(w => new { w.Id, w.DurationMinutes })
            .SingleOrDefaultAsync(ct);
        if (workout is null) return null;
        var restrictions = await db.TrainingSettings.AsNoTracking()
            .Where(s => s.UserId == userId).Select(s => s.Restrictions).SingleOrDefaultAsync(ct);
        var hasRestrictions = restrictions is { Length: > 0 };
        return new
        {
            workout.Id,
            WarmupMinutes = Math.Min(10, Math.Max(4, workout.DurationMinutes / 8)),
            CooldownMinutes = Math.Min(8, Math.Max(3, workout.DurationMinutes / 12)),
            Warmup = new[] { "Лёгкая активность с постепенным увеличением темпа",
                "Контролируемая суставная мобилизация без боли",
                "Один-два облегчённых пробных подхода перед рабочим упражнением" },
            Cooldown = new[] { "Постепенно снизить темп движения",
                "Спокойное дыхание и лёгкая подвижность по самочувствию" },
            Note = hasRestrictions
                ? "В анкете есть ограничения. Общие рекомендации не заменяют индивидуально разрешённую разминку."
                : "Рекомендации не добавляют фиктивные выполненные подходы и не изменяют план автоматически."
        };
    }
}
