using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

/// <summary>План на 28 дней; запись программы, занятий и упражнений одной транзакцией.</summary>
public sealed class WorkoutGenerationService(
    FitGyDbContext context,
    WorkoutSchedulingService scheduling,
    ExerciseSelectionService selection,
    WorkoutProgressionRules progression)
{
    public sealed record PlannedExercise(int ExerciseId, string Name, int Order,
        int Sets, int Repetitions, int RestSeconds, decimal? Weight, bool IsWarmup);
    public sealed record PlannedDay(DateOnly Date, int DayNumber, string Type,
        int? SequenceNumber, int? DurationMinutes, IReadOnlyList<PlannedExercise> Exercises);
    public sealed record PreviewResponse(DateOnly StartDate, DateOnly EndDate,
        string Goal, int TrainingDaysCount, int RestDaysCount, IReadOnlyList<PlannedDay> Days);
    public sealed record GenerateResult(int ProgramId, PreviewResponse Preview);

    public async Task<PreviewResponse> PreviewAsync(string userId, DateOnly startDate, CancellationToken ct)
    {
        var settings = await context.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new GenerationException("Заполните анкету тренировок.");

        if (settings.Restrictions is { Length: > 0 })
            throw new GenerationException("Для анкеты с ограничениями автоматический подбор пока недоступен: у упражнений нет проверенной разметки противопоказаний.");

        if (settings.TrainingDays is null || settings.TrainingDays.Length != settings.DaysPerWeek ||
            settings.DaysPerWeek is < 1 or > 7 || settings.SessionDurationMinutes is < 15 or > 180 ||
            settings.TrainingDays.Distinct().Count() != settings.TrainingDays.Length)
            throw new GenerationException("Некорректное расписание анкеты.");

        IReadOnlyList<DateOnly> dates;
        try { dates = scheduling.Schedule(startDate, settings.TrainingDays); }
        catch (ArgumentException ex) { throw new GenerationException(ex.Message); }

        var pool = await selection.GetCandidatesAsync(settings, ct);
        // Упражнения ориентировочно по 10–15 минут; минимально 2, максимально 6.
        var perWorkout = Math.Clamp(settings.SessionDurationMinutes / 15, 2, 6);
        if (pool.Count < perWorkout)
            throw new GenerationException($"Недостаточно подходящих размеченных упражнений: найдено {pool.Count}, требуется {perWorkout}. Проверьте справочник, основные мышцы и доступное оборудование.");

        var trainingDates = dates.ToHashSet();
        var days = new List<PlannedDay>(WorkoutSchedulingService.ProgramDays);
        var sequence = 0;
        for (var offset = 0; offset < WorkoutSchedulingService.ProgramDays; offset++)
        {
            var date = startDate.AddDays(offset);
            if (!trainingDates.Contains(date))
            {
                days.Add(new PlannedDay(date, offset + 1, "Rest", null, null, []));
                continue;
            }
            var week = offset / 7 + 1;
            var prescription = progression.For(settings.Goal, settings.FitnessLevel, week);
            var selected = selection.Select(pool, perWorkout, sequence);
            if (selected.Count != perWorkout)
                throw new GenerationException("Не удалось сформировать тренировку без повторений упражнений.");
            var exercises = selected.Select((e, index) => new PlannedExercise(
                e.Id, e.Name, index + 1, prescription.Sets, prescription.Repetitions,
                prescription.RestSeconds, null, false)).ToArray();
            days.Add(new PlannedDay(date, offset + 1, "Training", ++sequence,
                settings.SessionDurationMinutes, exercises));
        }
        return new PreviewResponse(startDate, startDate.AddDays(27),
            settings.Goal, sequence, 28 - sequence, days);
    }

    public async Task<GenerateResult> GenerateAsync(string userId, DateOnly startDate, CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        // Сериализуем генерацию по пользователю, включая конкурирующие запросы.
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(501, hashtext({userId}))", ct);

        if (await context.WorkoutPrograms.AsNoTracking().AnyAsync(x =>
                x.UserId == userId && x.StartDate == startDate, ct))
            throw new GenerationException("Программа с этой датой начала уже существует.");

        // Перечитываем анкету внутри транзакции, чтобы не использовать кэш предварительного просмотра.
        var preview = await PreviewAsync(userId, startDate, ct);
        var program = new WorkoutProgram
        {
            UserId = userId,
            Name = $"Программа на 28 дней с {startDate:dd.MM.yyyy}",
            Goal = preview.Goal,
            StartDate = preview.StartDate,
            EndDate = preview.EndDate,
            WorkoutsPerWeek = preview.TrainingDaysCount / 4,
            Status = "Planned"
        };
        context.WorkoutPrograms.Add(program);
        await context.SaveChangesAsync(ct);

        foreach (var day in preview.Days.Where(x => x.Type == "Training"))
        {
            var workout = new Workout
            {
                WorkoutProgramId = program.Id,
                Date = day.Date,
                DurationMinutes = day.DurationMinutes!.Value,
                SequenceNumber = day.SequenceNumber!.Value,
                Status = "Planned"
            };
            context.Workouts.Add(workout);
            await context.SaveChangesAsync(ct);
            foreach (var exercise in day.Exercises)
            {
                context.PlanWorkouts.Add(new PlanWorkout
                {
                    WorkoutId = workout.Id,
                    ExerciseId = exercise.ExerciseId,
                    Sets = exercise.Sets,
                    Repetitions = exercise.Repetitions,
                    Weight = exercise.Weight,
                    Order = exercise.Order,
                    RestSeconds = exercise.RestSeconds,
                    IsWarmup = exercise.IsWarmup
                });
            }
        }
        await context.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new GenerateResult(program.Id, preview);
    }
}

public sealed class GenerationException(string message) : Exception(message);
