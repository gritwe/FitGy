using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class DashboardService(FitGyDbContext db, NutritionProgressService nutrition)
{
    public sealed record WorkoutCard(int Id, int ProgramId, string ProgramName, DateOnly Date,
        int DurationMinutes, string Status, int ExerciseCount, int? SessionId, string? SessionStatus);
    public sealed record WeightCard(DateOnly Date, decimal WeightKg);
    public sealed record NutritionCard(int? TargetCalories, int PlannedMeals, int EatenMeals,
        int SkippedMeals, decimal? EatenCalories, decimal? Proteins, decimal? Fats,
        decimal? Carbohydrates, int ItemsWithoutNutrition, decimal? ProteinsTarget, decimal? FatsTarget, decimal? CarbohydratesTarget);
    public sealed record Dashboard(DateOnly Date, bool HasActiveProgram, bool IsRestDay,
        IReadOnlyList<WorkoutCard> TodayWorkouts, IReadOnlyList<WorkoutCard> UnfinishedWorkouts,
        WorkoutCard? NextWorkout, WeightCard? LatestWeight, IReadOnlyList<WeightCard> WeightHistory, NutritionCard Nutrition,
        int CompletedLast28Days, int PlannedLast28Days);

    public async Task<Dashboard> GetAsync(string userId, DateOnly date, CancellationToken ct)
    {
        var start = date.AddDays(-27);
        var hasProgram = await db.WorkoutPrograms.AsNoTracking()
            .AnyAsync(p => p.UserId == userId && !p.IsArchived && p.StartDate <= date && p.EndDate >= date, ct);

        var rows = await (from w in db.Workouts.AsNoTracking()
                          join program in db.WorkoutPrograms on w.WorkoutProgramId equals program.Id
                          where program.UserId == userId && (w.Date >= start ||
                              db.WorkoutSessions.Any(s => s.WorkoutId == w.Id && s.Status == "InProgress"))
                          orderby w.Date, w.Id
                          select new
                          {
                              w.Id, w.WorkoutProgramId, ProgramName = program.Name, program.IsArchived,
                              w.Date, w.DurationMinutes, w.Status,
                              ExerciseCount = db.PlanWorkouts.Count(plan => plan.WorkoutId == w.Id)
                          }).ToListAsync(ct);

        var workoutIds = rows.Select(w => w.Id).ToArray();
        var sessions = await db.WorkoutSessions.AsNoTracking()
            .Where(s => workoutIds.Contains(s.WorkoutId))
            .OrderByDescending(s => s.StartedAtUtc).ThenByDescending(s => s.Id)
            .Select(s => new { s.Id, s.WorkoutId, s.Status })
            .ToListAsync(ct);
        var byWorkout = sessions.GroupBy(s => s.WorkoutId)
            .ToDictionary(g => g.Key, g => g.First());

        WorkoutCard Card(int id, int programId, string name, DateOnly day, int duration,
            string status, int exerciseCount)
        {
            byWorkout.TryGetValue(id, out var session);
            return new WorkoutCard(id, programId, name, day, duration, status,
                exerciseCount, session?.Id, session?.Status);
        }

        var cards = rows.Select(w => Card(w.Id, w.WorkoutProgramId, w.ProgramName,
            w.Date, w.DurationMinutes, w.Status, w.ExerciseCount)).ToArray();
        var scheduled = rows.Where(w => !w.IsArchived).Select(w => w.Id).ToHashSet();
        var today = cards.Where(w => w.Date == date && scheduled.Contains(w.Id)).ToArray();
        var unfinished = cards.Where(w => w.SessionStatus == "InProgress")
            .OrderByDescending(w => w.Date).Take(5).ToArray();
        var next = cards.FirstOrDefault(w => w.Date > date && w.SessionStatus != "Completed" && scheduled.Contains(w.Id));
        var last28 = cards.Where(w => w.Date >= start && w.Date <= date).ToArray();

        var latest = await db.BodyMeasurements.AsNoTracking()
            .Where(m => m.UserId == userId && m.Date <= date && m.WeightKg.HasValue)
            .OrderByDescending(m => m.Date).ThenByDescending(m => m.Id)
            .Select(m => new { m.Date, m.WeightKg })
            .FirstOrDefaultAsync(ct);

        var history = await db.BodyMeasurements.AsNoTracking()
            .Where(m => m.UserId == userId && m.Date >= date.AddDays(-28) && m.Date <= date && m.WeightKg.HasValue)
            .OrderBy(m => m.Date).ThenBy(m => m.Id)
            .Select(m => new WeightCard(m.Date, m.WeightKg!.Value))
            .ToListAsync(ct);
        var settings = await db.NutritionSettings.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new { s.Proteins, s.Fats, s.Carbohydrates })
            .FirstOrDefaultAsync(ct);
        var report = await nutrition.GetAsync(userId, date, date, ct);
        var day = report.Days.FirstOrDefault();
        var eaten = day?.EatenNutrition;
        var nutritionCard = new NutritionCard(report.DailyCalorieTarget,
            day?.PlannedMeals ?? 0, day?.EatenMeals ?? 0, day?.SkippedMeals ?? 0,
            eaten?.Calories, eaten?.Proteins, eaten?.Fats, eaten?.Carbohydrates,
            day?.ItemsWithoutNutrition ?? 0,
            settings is { Proteins: > 0 } ? settings.Proteins : null,
            settings is { Fats: > 0 } ? settings.Fats : null,
            settings is { Carbohydrates: > 0 } ? settings.Carbohydrates : null);

        return new Dashboard(date, hasProgram, hasProgram && today.Length == 0,
            today, unfinished, next,
            latest is null || !latest.WeightKg.HasValue ? null : new WeightCard(latest.Date, latest.WeightKg.Value),
            history, nutritionCard,
            last28.Count(w => w.SessionStatus == "Completed"), last28.Length);
    }
}
