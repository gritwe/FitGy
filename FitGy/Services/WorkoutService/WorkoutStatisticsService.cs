using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutStatisticsService(FitGyDbContext db)
{
    public sealed record WeekSummary(DateOnly WeekStart, int Planned, int Completed, int Quick, int Detailed);
    public sealed record Statistics(
        DateOnly From, DateOnly To, int PlannedWorkouts, int CompletedWorkouts,
        int QuickCompletions, int DetailedCompletions, int InProgress,
        int Missed, int Upcoming, int CompletedSets, int CompletedRepetitions,
        decimal KnownVolumeKg, int WeightedSets, int ActiveMinutes,
        decimal? AverageRating, IReadOnlyList<WeekSummary> Weeks)
    {
        public decimal? CompletionPercent => PlannedWorkouts == 0 ? null :
            Math.Round(100m * CompletedWorkouts / PlannedWorkouts, 1);
    }

    public sealed record PersonalRecord(
        int ExerciseId, string ExerciseName, int CompletedSets,
        decimal? MaxWeightKg, int MaxRepetitions, decimal? MaxSetVolumeKg,
        DateOnly LastPerformedDate);
    public sealed record ExerciseDay(DateOnly Date, decimal? MaxWeightKg, int MaxRepetitions);

    private sealed record WorkoutRow(int Id, DateOnly Date, string Status, bool HasLegacyResults);
    private sealed record SessionRow(int WorkoutId, string Status, string? CompletionMode,
        DateTime StartedAtUtc, DateTime? CompletedAtUtc, int TotalPausedSeconds, int? Rating);
    private sealed record CompletedSetRow(int WorkoutId, int ExerciseId, string ExerciseName,
        DateOnly Date, int Repetitions, decimal? Weight);

    public async Task<Statistics> GetStatisticsAsync(string userId, DateOnly from,
        DateOnly to, CancellationToken ct)
    {
        var workouts = await db.WorkoutsForUser(userId).AsNoTracking()
            .Where(w => w.Date >= from && w.Date <= to)
            .Select(w => new WorkoutRow(w.Id, w.Date, w.Status,
                db.WorkoutResults.Any(r => r.WorkoutId == w.Id && r.WorkoutSessionId == null))).ToListAsync(ct);

        var workoutIds = workouts.Select(workout => workout.Id).ToArray();
        var sessions = await db.WorkoutSessions.AsNoTracking()
            .Where(s => workoutIds.Contains(s.WorkoutId))
            .Select(s => new SessionRow(s.WorkoutId, s.Status, s.CompletionMode,
                s.StartedAtUtc, s.CompletedAtUtc, s.TotalPausedSeconds, s.Rating))
            .ToListAsync(ct);

        var sets = await CompletedSets(userId, from, to).ToListAsync(ct);
        var sessionsByWorkout = sessions.ToDictionary(s => s.WorkoutId);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var completed = sessions.Where(s => s.Status == "Completed").ToArray();
        var quick = completed.Count(s => s.CompletionMode == "Quick");
        var detailed = completed.Length - quick;
        var inProgress = sessions.Count(s => s.Status == "InProgress");
        var unstarted = workouts.Where(w => !w.HasLegacyResults && !sessionsByWorkout.ContainsKey(w.Id)).ToArray();
        var missed = unstarted.Count(w => w.Status == "Skipped" || w.Date < today && w.Status != "Completed");
        var upcoming = unstarted.Count(w => w.Date >= today && w.Status == "Planned");
        var activeMinutes = completed.Where(s => s.CompletionMode != "Quick" && s.CompletedAtUtc != null)
            .Sum(s => Math.Max(0, (int)Math.Floor(
                ((s.CompletedAtUtc!.Value - s.StartedAtUtc).TotalSeconds - s.TotalPausedSeconds) / 60.0)));
        var ratings = completed.Where(s => s.Rating.HasValue).Select(s => s.Rating!.Value).ToArray();
        var weightedSets = sets.Where(s => s.Weight > 0 && s.Repetitions > 0).ToArray();

        static DateOnly Monday(DateOnly date) =>
            date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

        var weeks = workouts.GroupBy(w => Monday(w.Date))
            .OrderBy(g => g.Key)
            .Select(g => new WeekSummary(g.Key, g.Count(),
                g.Count(w => sessionsByWorkout.TryGetValue(w.Id, out var s) && s.Status == "Completed"),
                g.Count(w => sessionsByWorkout.TryGetValue(w.Id, out var s) &&
                    s.Status == "Completed" && s.CompletionMode == "Quick"),
                g.Count(w => sessionsByWorkout.TryGetValue(w.Id, out var s) &&
                    s.Status == "Completed" && s.CompletionMode != "Quick")))
            .ToArray();

        return new Statistics(from, to, workouts.Count, completed.Length, quick, detailed,
            inProgress, missed, upcoming, sets.Count, sets.Sum(s => s.Repetitions),
            weightedSets.Sum(s => s.Weight!.Value * s.Repetitions), weightedSets.Length,
            activeMinutes, ratings.Length == 0 ? null : Math.Round((decimal)ratings.Average(), 2), weeks);
    }

    public async Task<IReadOnlyList<PersonalRecord>> GetRecordsAsync(string userId,
        DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var sets = await CompletedSets(userId, from, to).ToListAsync(ct);
        return sets.GroupBy(s => new { s.ExerciseId, s.ExerciseName })
            .Select(g => new PersonalRecord(g.Key.ExerciseId, g.Key.ExerciseName, g.Count(),
                g.Any(s => s.Weight > 0) ? g.Where(s => s.Weight > 0).Max(s => s.Weight) : null,
                g.Max(s => s.Repetitions),
                g.Any(s => s.Weight > 0 && s.Repetitions > 0)
                    ? g.Where(s => s.Weight > 0 && s.Repetitions > 0)
                        .Max(s => s.Weight!.Value * s.Repetitions)
                    : null,
                g.Max(s => s.Date)))
            .OrderBy(r => r.ExerciseName).ThenBy(r => r.ExerciseId).ToArray();
    }

    public async Task<IReadOnlyList<ExerciseDay>> GetExerciseTrendAsync(string userId, int exerciseId,
        DateOnly from, DateOnly to, CancellationToken ct)
    {
        var sets = await CompletedSets(userId, from, to, exerciseId).ToListAsync(ct);
        return sets.GroupBy(s => s.Date).OrderBy(g => g.Key)
            .Select(g => new ExerciseDay(g.Key, g.Max(s => s.Weight), g.Max(s => s.Repetitions))).ToArray();
    }

    private IQueryable<CompletedSetRow> CompletedSets(string userId, DateOnly? from, DateOnly? to,
        int? exerciseId = null)
    {
        var query = from set in db.WorkoutSets.AsNoTracking()
                    join result in db.WorkoutResults on set.WorkoutResultId equals result.Id
                    join session in db.WorkoutSessions on result.WorkoutSessionId equals (int?)session.Id
                    join workout in db.WorkoutsForUser(userId) on result.WorkoutId equals workout.Id
                    join exercise in db.Exercises on result.ExerciseId equals exercise.Id
                    where set.IsCompleted && session.Status == "Completed" && session.CompletionMode != "Quick"
                    select new { result, set, workout, exercise };
        if (from.HasValue)
            query = query.Where(row => row.workout.Date >= from.Value);
        if (to.HasValue)
            query = query.Where(row => row.workout.Date <= to.Value);
        if (exerciseId.HasValue)
            query = query.Where(row => row.result.ExerciseId == exerciseId.Value);

        return query.Select(row => new CompletedSetRow(row.result.WorkoutId, row.result.ExerciseId,
            row.exercise.Name, row.workout.Date, row.set.Repetitions, row.set.Weight));
    }
}
