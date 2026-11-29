using System.Security.Cryptography;
using System.Text.Json;
using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutGenerationService(
    FitGyDbContext context,
    WorkoutSchedulingService scheduling,
    ExerciseSelectionService selection,
    WorkoutProgressionRules progression)
{
    public sealed record PlannedExercise(int ExerciseId, string Name, int Order,
        int Sets, int Repetitions, int RestSeconds, decimal? Weight, bool IsWarmup,
        int RepetitionsMax, int RepsInReserve, string Pattern, string? Notes);
    public sealed record PlannedDay(DateOnly Date, int DayNumber, string Type,
        int? SequenceNumber, int? DurationMinutes, IReadOnlyList<PlannedExercise> Exercises,
        string Title, string Phase, string? Warmup);
    public sealed record GroupVolume(string Name, int DirectSets, int IndirectSets, int Exposures);
    public sealed record WeeklyVolume(int Week, IReadOnlyList<GroupVolume> Groups);
    public sealed record PreviewResponse(DateOnly StartDate, DateOnly EndDate,
        string Goal, int TrainingDaysCount, int RestDaysCount, IReadOnlyList<PlannedDay> Days,
        int Weeks, int Variant, string Scheme, IReadOnlyList<string> Warnings,
        IReadOnlyList<WeeklyVolume> WeeklyVolume, string? PreviewToken = null, bool Deload = false);
    public sealed record GenerateResult(int ProgramId, PreviewResponse Preview);

    public static bool SupportsScheme(string? scheme) =>
        scheme is null or "auto" or "full-body" or "upper-lower" or "push-pull-legs";

    public async Task<PreviewResponse> PreviewAsync(string userId, DateOnly startDate, CancellationToken ct,
        int weeks = WorkoutSchedulingService.DefaultProgramWeeks, int variant = 0, bool deload = false, string? scheme = null)
    {
        var settings = await context.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new GenerationException("Сначала заполните и сохраните анкету тренировок.");

        if (settings.TrainingDays is null || settings.TrainingDays.Length != settings.DaysPerWeek ||
            settings.DaysPerWeek is < 1 or > 7 || settings.SessionDurationMinutes is < 15 or > 180 ||
            !WorkoutProgressionRules.SupportsGoal(settings.Goal) || ExerciseSelectionService.Level(settings.FitnessLevel) is null)
            throw new GenerationException("Проверьте расписание, цель, длительность и уровень подготовки в анкете.");

        IReadOnlyList<DateOnly> dates;
        try
        {
            dates = scheduling.Schedule(startDate, settings.TrainingDays, weeks);
        }
        catch (ArgumentException ex)
        {
            throw new GenerationException(ex.Message);
        }

        var pool = await selection.GetCandidatesAsync(settings, ct);
        var preview = new WorkoutPlanBuilder(progression).Build(settings, startDate, weeks, variant, deload, dates, pool, scheme);
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(preview));
        return preview with { PreviewToken = Convert.ToHexString(fingerprint) };
    }

    public async Task<GenerateResult> GenerateAsync(string userId, DateOnly startDate, CancellationToken ct,
        int weeks = WorkoutSchedulingService.DefaultProgramWeeks, int variant = 0, string? previewToken = null,
        bool deload = false, string? scheme = null)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await WorkoutProgramPeriod.LockAsync(context, userId, ct);

        var preview = await PreviewAsync(userId, startDate, ct, weeks, variant, deload, scheme);
        if (previewToken is not null && !string.Equals(previewToken, preview.PreviewToken, StringComparison.Ordinal))
            throw new GenerationException("Предпросмотр устарел. Сформируйте план заново и проверьте его перед сохранением.");
        if (await WorkoutProgramPeriod.IsOccupiedAsync(context, userId, preview.StartDate, preview.EndDate, ct: ct))
            throw new GenerationException(WorkoutProgramPeriod.ConflictMessage);

        var program = new WorkoutProgram
        {
            UserId = userId,
            Name = $"{preview.Scheme} · {startDate:dd.MM.yyyy}",
            Goal = preview.Goal,
            StartDate = preview.StartDate,
            EndDate = preview.EndDate,
            WorkoutsPerWeek = preview.TrainingDaysCount / weeks,
            Status = "Planned"
        };
        context.WorkoutPrograms.Add(program);
        await context.SaveChangesAsync(ct);
        var workouts = preview.Days.Where(day => day.Type == "Training")
            .Select(day => (Day: day, Workout: new Workout
            {
                WorkoutProgramId = program.Id,
                Date = day.Date,
                DurationMinutes = day.DurationMinutes!.Value,
                SequenceNumber = day.SequenceNumber!.Value,
                Title = day.Title,
                IsRecovery = day.Phase is "Восстановление" or "Сниженный объём",
                Status = "Planned"
            })).ToArray();
        context.Workouts.AddRange(workouts.Select(row => row.Workout));
        await context.SaveChangesAsync(ct);
        foreach (var (day, workout) in workouts)
        {
            foreach (var exercise in day.Exercises)
            {
                context.PlanWorkouts.Add(new PlanWorkout
                {
                    WorkoutId = workout.Id,
                    ExerciseId = exercise.ExerciseId,
                    Sets = exercise.Sets,
                    Repetitions = exercise.Repetitions,
                    RepetitionsMax = exercise.RepetitionsMax,
                    RepsInReserve = exercise.RepsInReserve,
                    Weight = exercise.Weight,
                    Order = exercise.Order,
                    RestSeconds = exercise.RestSeconds,
                    IsWarmup = exercise.IsWarmup,
                    Notes = exercise.Notes
                });
            }
        }
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(program.Id, preview);
    }
}

public sealed class GenerationException(string message) : Exception(message);
