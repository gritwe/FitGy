using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutTemplateService(FitGyDbContext db)
{
    public sealed class TemplateException(int status, string message) : Exception(message)
    {
        public int Status { get; } = status;
    }
    public sealed record CreateRequest(int WorkoutId, string Name);
    public sealed record CustomExercise(int ExerciseId, int Sets, int Repetitions,
        decimal? Weight, int RestSeconds, bool IsWarmup = false, string? Notes = null);
    public sealed record CustomRequest(string Name, CustomExercise[] Exercises);
    public sealed record ScheduleRequest(int ProgramId, DateOnly Date, int DurationMinutes);
    public sealed record ScheduledWorkout(int WorkoutId, int ProgramId);
    public sealed record TemplateItem(int ExerciseId, string ExerciseName, int Order,
        int Sets, int Repetitions, decimal? Weight, int RestSeconds, bool IsWarmup, string? Notes,
        int? RepetitionsMax = null, int? RepsInReserve = null);
    public sealed record TemplateDetail(int Id, string Name, string? Goal, DateTime CreatedAtUtc,
        IReadOnlyList<TemplateItem> Exercises);

    private static TemplateException NotFound() => new(404, "Шаблон или тренировка не найдены.");
    private static TemplateException Conflict(string message) => new(409, message);
    private static TemplateException Invalid(string message) => new(400, message);

    public async Task<IReadOnlyList<object>> ListAsync(string userId, CancellationToken ct)
    {
        var rows = await db.WorkoutTemplates.AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => new { t.Id, t.Name, t.Goal, t.CreatedAtUtc,
                ExerciseCount = db.WorkoutTemplateExercises.Count(item => item.WorkoutTemplateId == t.Id) })
            .ToListAsync(ct);
        return rows.Cast<object>().ToArray();
    }

    public async Task<TemplateDetail?> GetAsync(string userId, int templateId, CancellationToken ct)
    {
        var template = await db.WorkoutTemplates.AsNoTracking()
            .Where(t => t.Id == templateId && t.UserId == userId)
            .Select(t => new { t.Id, t.Name, t.Goal, t.CreatedAtUtc })
            .SingleOrDefaultAsync(ct);
        if (template is null) return null;
        var items = await db.WorkoutTemplateExercises.AsNoTracking()
            .Where(e => e.WorkoutTemplateId == templateId)
            .OrderBy(e => e.Order).ThenBy(e => e.Id)
            .Select(e => new TemplateItem(e.ExerciseId, db.Exercises.Where(exercise => exercise.Id == e.ExerciseId).Select(exercise => exercise.Name).First(), e.Order,
                e.Sets, e.Repetitions, e.Weight, e.RestSeconds, e.IsWarmup, e.Notes, e.RepetitionsMax, e.RepsInReserve))
            .ToListAsync(ct);
        return new(template.Id, template.Name, template.Goal, template.CreatedAtUtc, items);
    }

    public async Task<TemplateDetail> CreateAsync(string userId, CreateRequest request, CancellationToken ct)
    {
        if (request is null || request.WorkoutId <= 0 || string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Trim().Length > 120) throw Invalid("Укажите workoutId и название до 120 символов.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var workout = await db.LockWorkoutAsync(request.WorkoutId, userId, ct) ?? throw NotFound();
        var plans = await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.WorkoutId == workout.Id)
            .OrderBy(p => p.Order).ThenBy(p => p.Id).ToListAsync(ct);
        if (plans.Count is < 1 or > 30)
            throw Conflict("В шаблоне должно быть от 1 до 30 упражнений.");
        if (plans.Select(p => p.ExerciseId).Distinct().Count() != plans.Count)
            throw Conflict("Повторяющиеся упражнения в шаблоне не поддерживаются.");
        var goal = await db.WorkoutPrograms.AsNoTracking()
            .Where(p => p.Id == workout.WorkoutProgramId).Select(p => p.Goal).SingleAsync(ct);
        var template = new WorkoutTemplate
        {
            UserId = userId, Name = request.Name.Trim(), Goal = goal, CreatedAtUtc = DateTime.UtcNow
        };
        db.WorkoutTemplates.Add(template);
        await db.SaveChangesAsync(ct);
        db.WorkoutTemplateExercises.AddRange(plans.Select((p, index) => new WorkoutTemplateExercise
        {
            WorkoutTemplateId = template.Id, ExerciseId = p.ExerciseId, Order = index + 1, Sets = p.Sets,
            Repetitions = p.Repetitions, RepetitionsMax = p.RepetitionsMax, RepsInReserve = p.RepsInReserve,
            Weight = p.Weight, RestSeconds = p.RestSeconds, IsWarmup = p.IsWarmup, Notes = p.Notes
        }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await GetAsync(userId, template.Id, ct))!;
    }

    public async Task DeleteAsync(string userId, int templateId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var template = await db.WorkoutTemplates
            .SingleOrDefaultAsync(t => t.Id == templateId && t.UserId == userId, ct) ?? throw NotFound();
        db.WorkoutTemplates.Remove(template);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<TemplateDetail> CreateCustomAsync(string userId, CustomRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120 ||
            request.Exercises is null || request.Exercises.Length is < 1 or > 30 ||
            request.Exercises.Any(e => e is null || e.ExerciseId <= 0 || e.Sets is < 1 or > 20 ||
                e.Repetitions is < 0 or > 1000 || e.Weight is < 0 or > 999999.99m ||
                e.RestSeconds is < 0 or > 3600 || e.Notes?.Length > 1000))
            throw Invalid("Укажите название и от 1 до 30 упражнений с допустимой нагрузкой.");
        var ids = request.Exercises.Select(exercise => exercise.ExerciseId).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            throw Invalid("Каждое упражнение можно добавить только один раз.");
        var exercises = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id) && e.Status.ToLower() == "active")
            .ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        if (exercises.Count != ids.Length)
            throw Invalid("Некоторые упражнения отсутствуют или недоступны.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var template = new WorkoutTemplate
        {
            UserId = userId, Name = request.Name.Trim(), CreatedAtUtc = DateTime.UtcNow
        };
        db.WorkoutTemplates.Add(template);
        await db.SaveChangesAsync(ct);
        var templateExercises = request.Exercises.Select((e, index) => new WorkoutTemplateExercise
        {
            WorkoutTemplateId = template.Id, ExerciseId = e.ExerciseId, Order = index + 1, Sets = e.Sets,
            Repetitions = e.Repetitions, Weight = e.Weight, RestSeconds = e.RestSeconds, IsWarmup = e.IsWarmup,
            Notes = string.IsNullOrWhiteSpace(e.Notes) ? null : e.Notes.Trim()
        }).ToArray();
        db.WorkoutTemplateExercises.AddRange(templateExercises);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var items = templateExercises.Select(e => new TemplateItem(e.ExerciseId, exercises[e.ExerciseId], e.Order,
            e.Sets, e.Repetitions, e.Weight, e.RestSeconds, e.IsWarmup, e.Notes)).ToArray();
        return new(template.Id, template.Name, template.Goal, template.CreatedAtUtc, items);
    }

    public async Task<object> ApplyAsync(string userId, int templateId, int workoutId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.LockWorkoutAsync(workoutId, userId, ct) == null) throw NotFound();
        if (await WorkoutEditingService.HasStartedAsync(db, workoutId, ct))
            throw Conflict("Нельзя применять шаблон после начала тренировки или записи результатов.");
        var items = await GetApplicableItemsAsync(userId, templateId, ct);
        var existing = await db.PlanWorkouts.Where(p => p.WorkoutId == workoutId).ToListAsync(ct);
        db.PlanWorkouts.RemoveRange(existing);
        await db.SaveChangesAsync(ct);
        db.PlanWorkouts.AddRange(ToPlan(items, workoutId));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { TemplateId = templateId, WorkoutId = workoutId, ExerciseCount = items.Length };
    }

    public async Task<ScheduledWorkout> ScheduleAsync(string userId, int templateId,
        ScheduleRequest request, CancellationToken ct)
    {
        if (request.ProgramId <= 0 || request.Date == default || request.DurationMinutes is < 15 or > 180)
            throw Invalid("Укажите программу, дату и продолжительность от 15 до 180 минут.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var programs = await db.WorkoutPrograms.FromSqlInterpolated($"""
            SELECT * FROM "WorkoutPrograms" WHERE "Id" = {request.ProgramId}
            AND "UserId" = {userId} FOR UPDATE
            """).AsNoTracking().ToListAsync(ct);
        var program = programs.SingleOrDefault() ?? throw NotFound();
        if (program.IsArchived) throw Conflict("Архивная программа доступна только для просмотра.");
        if (request.Date < program.StartDate || request.Date > program.EndDate)
            throw Invalid("Дата должна находиться в пределах программы.");
        var workouts = db.Workouts.Where(w => w.WorkoutProgramId == program.Id);
        if (await workouts.AnyAsync(w => w.Date == request.Date, ct))
            throw Conflict("Дата уже занята. Выберите день отдыха.");
        var items = await GetApplicableItemsAsync(userId, templateId, ct);
        var sequence = await workouts.MaxAsync(w => (int?)w.SequenceNumber, ct) ?? 0;
        if (sequence == int.MaxValue)
            throw Conflict("Невозможно присвоить следующему занятию номер.");
        var workout = new Workout
        {
            WorkoutProgramId = program.Id, Date = request.Date,
            DurationMinutes = request.DurationMinutes, SequenceNumber = sequence + 1, Status = "Planned"
        };
        db.Workouts.Add(workout);
        await db.SaveChangesAsync(ct);
        db.PlanWorkouts.AddRange(ToPlan(items, workout.Id));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(workout.Id, program.Id);
    }

    private async Task<WorkoutTemplateExercise[]> GetApplicableItemsAsync(string userId, int templateId,
        CancellationToken ct)
    {
        if (!await db.WorkoutTemplates.AnyAsync(t => t.Id == templateId && t.UserId == userId, ct))
            throw NotFound();
        var items = await db.WorkoutTemplateExercises.AsNoTracking()
            .Where(item => item.WorkoutTemplateId == templateId)
            .OrderBy(item => item.Order).ThenBy(item => item.Id).ToArrayAsync(ct);
        if (items.Length == 0 || items.Select(x => x.ExerciseId).Distinct().Count() != items.Length)
            throw Conflict("Шаблон пуст или содержит повторяющиеся упражнения.");
        var settings = await db.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, ct) ??
            throw Conflict("Перед применением шаблона заполните анкету тренировок.");
        HashSet<string> exclusions;
        try { exclusions = await WorkoutEditingService.ReadMatchingExclusionsAsync(db, settings, ct); }
        catch (GenerationException error) { throw Conflict(error.Message); }
        var allowedEquipment = (settings.EquipmentIds ?? []).ToHashSet();
        var ids = items.Select(i => i.ExerciseId).ToArray();
        var exercises = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id))
            .Select(e => new
            {
                e.Name, e.Status, e.IsBodyweight,
                EquipmentIds = db.ExerciseEquipments.Where(link => link.ExerciseId == e.Id)
                    .Select(link => link.EquipmentId).ToArray()
            }).ToListAsync(ct);
        if (exercises.Count != items.Length || exercises.Any(e =>
            !string.Equals(e.Status, "active", StringComparison.OrdinalIgnoreCase) ||
            exclusions.Contains(ExerciseSelectionService.Normalize(e.Name)) ||
            !ExerciseSelectionService.HasEquipment(e.IsBodyweight,
                e.EquipmentIds, allowedEquipment)))
            throw Conflict("В шаблоне есть недоступные упражнения или оборудование.");
        return items;
    }

    private static IEnumerable<PlanWorkout> ToPlan(WorkoutTemplateExercise[] items, int workoutId) =>
        items.Select((e, index) => new PlanWorkout
        {
            WorkoutId = workoutId, ExerciseId = e.ExerciseId, Order = index + 1,
            Sets = e.Sets, Repetitions = e.Repetitions, RepetitionsMax = e.RepetitionsMax,
            RepsInReserve = e.RepsInReserve, Weight = e.Weight,
            RestSeconds = e.RestSeconds, IsWarmup = e.IsWarmup, Notes = e.Notes
        });
}
