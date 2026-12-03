using System.Security.Cryptography;
using System.Text.Json;
using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutGenerationService(
    FitGyDbContext context,
    WorkoutSchedulingService scheduling,
    ExerciseSelectionService selection)
{
    public sealed record PlannedExercise(int ExerciseId, string Name, int Order,
        int Sets, int Repetitions, int RestSeconds);
    public sealed record PlannedDay(DateOnly Date, string Type,
        int? SequenceNumber, int? DurationMinutes, IReadOnlyList<PlannedExercise> Exercises, string Title);
    public sealed record PreviewResponse(DateOnly StartDate, DateOnly EndDate,
        string Goal, int TrainingDaysCount, int RestDaysCount, IReadOnlyList<PlannedDay> Days,
        IReadOnlyList<string> Warnings, string? PreviewToken = null);
    public sealed record GenerateResult(int ProgramId, PreviewResponse Preview);

    public async Task<PreviewResponse> PreviewAsync(string userId, DateOnly startDate, CancellationToken ct,
        int weeks = WorkoutSchedulingService.DefaultProgramWeeks)
    {
        var settings = await context.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new GenerationException("Сначала заполните и сохраните анкету тренировок.");

        if (settings.TrainingDays is null || settings.TrainingDays.Length != settings.DaysPerWeek ||
            settings.DaysPerWeek is < 1 or > 7 || settings.SessionDurationMinutes is < 15 or > 180 ||
            settings.Goal is not ("strength" or "muscle-gain" or "endurance" or "weight-loss" or "general-fitness") ||
            ExerciseSelectionService.Level(settings.FitnessLevel) is null)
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
        var preview = WorkoutPlanBuilder.Build(settings, startDate, weeks, dates, pool);
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(preview));
        return preview with { PreviewToken = Convert.ToHexString(fingerprint) };
    }

    public async Task<GenerateResult> GenerateAsync(string userId, DateOnly startDate, CancellationToken ct,
        int weeks = WorkoutSchedulingService.DefaultProgramWeeks, string? previewToken = null)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        await WorkoutProgramPeriod.LockAsync(context, userId, ct);

        var preview = await PreviewAsync(userId, startDate, ct, weeks);
        if (previewToken is not null && !string.Equals(previewToken, preview.PreviewToken, StringComparison.Ordinal))
            throw new GenerationException("Предпросмотр устарел. Сформируйте план заново и проверьте его перед сохранением.");
        if (await WorkoutProgramPeriod.IsOccupiedAsync(context, userId, preview.StartDate, preview.EndDate, ct: ct))
            throw new GenerationException(WorkoutProgramPeriod.ConflictMessage);

        var program = new WorkoutProgram
        {
            UserId = userId,
            Name = $"Программа от {startDate:dd.MM.yyyy}",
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
                    Order = exercise.Order,
                    RestSeconds = exercise.RestSeconds
                });
            }
        }
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(program.Id, preview);
    }
}

public sealed class GenerationException(string message) : Exception(message);
