using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutProgressionService(FitGyDbContext db)
{
    public sealed record Recommendation(int PlanId, int ExerciseId, string ExerciseName,
        int PlannedSets, int PlannedRepetitions, decimal? PlannedWeight,
        int SuggestedSets, int SuggestedRepetitions, decimal? SuggestedWeight,
        string Reason, int CompletedPreviousSessions);

    private sealed record PlannedLoad(int Id, int ExerciseId, string Name, bool IsBodyweight, bool IsWarmup,
        int Sets, int Repetitions, int? RepetitionsMax, int? RepsInReserve, decimal? Weight);
    private sealed record CompletedSet(int Repetitions, int? RepsInReserve, decimal? Weight);

    public async Task<IReadOnlyList<Recommendation>?> GetAsync(string userId, int workoutId, CancellationToken ct)
    {
        var workout = await db.WorkoutsForUser(userId).AsNoTracking()
            .Where(w => w.Id == workoutId)
            .Select(w => new { w.Date, w.IsRecovery })
            .SingleOrDefaultAsync(ct);
        if (workout is null) return null;
        var plans = await db.PlanWorkouts.AsNoTracking()
            .Where(p => p.WorkoutId == workoutId)
            .OrderBy(p => p.Order).ThenBy(p => p.Id)
            .Select(p => new PlannedLoad(p.Id, p.ExerciseId, db.Exercises.Where(e => e.Id == p.ExerciseId).Select(e => e.Name).First(),
                db.Exercises.Any(e => e.Id == p.ExerciseId && e.IsBodyweight),
                p.IsWarmup, p.Sets, p.Repetitions, p.RepetitionsMax, p.RepsInReserve, p.Weight))
            .ToListAsync(ct);
        var exerciseIds = plans.Where(plan => !plan.IsWarmup && !workout.IsRecovery)
            .Select(plan => plan.ExerciseId).Distinct().ToArray();
        var history = from result in db.WorkoutResults.AsNoTracking()
                      join session in db.WorkoutSessions on result.WorkoutSessionId equals (int?)session.Id
                      join previousWorkout in db.WorkoutsForUser(userId) on result.WorkoutId equals previousWorkout.Id
                      where exerciseIds.Contains(result.ExerciseId) &&
                          previousWorkout.Date < workout.Date && !previousWorkout.IsRecovery &&
                          session.Status == "Completed" && session.CompletionMode == "Detailed" &&
                          !db.PlanWorkouts.Any(plan => plan.WorkoutId == result.WorkoutId &&
                              plan.ExerciseId == result.ExerciseId && plan.IsWarmup)
                      select new { result.Id, result.WorkoutId, result.ExerciseId, previousWorkout.Date, session.CompletedAtUtc };

        var recentGroups = await history.GroupBy(result => result.ExerciseId)
            .Select(group => new
            {
                group.Key,
                Results = group.OrderByDescending(result => result.Date)
                    .ThenByDescending(result => result.CompletedAtUtc)
                    .ThenByDescending(result => result.Id).Take(2).ToList()
            })
            .ToListAsync(ct);
        var recent = recentGroups.SelectMany(group => group.Results).ToArray();
        var recentByExercise = recentGroups.ToDictionary(group => group.Key, group => group.Results);
        var workoutIds = recent.Select(result => result.WorkoutId).Distinct().ToArray();
        var resultIds = recent.Select(result => result.Id).ToArray();
        var previousLoads = await db.PlanWorkouts.AsNoTracking()
            .Where(plan => workoutIds.Contains(plan.WorkoutId) && exerciseIds.Contains(plan.ExerciseId))
            .Select(plan => new { plan.WorkoutId, plan.ExerciseId, plan.Sets, plan.RepetitionsMax })
            .ToDictionaryAsync(plan => (plan.WorkoutId, plan.ExerciseId), ct);
        var previousSets = await db.WorkoutSets.AsNoTracking()
            .Where(set => resultIds.Contains(set.WorkoutResultId) && set.IsCompleted)
            .OrderBy(set => set.SetNumber)
            .Select(set => new { set.WorkoutResultId, set.SetNumber, set.Repetitions, set.RepsInReserve, set.Weight })
            .ToListAsync(ct);
        var setsByResult = previousSets.ToLookup(set => set.WorkoutResultId);

        var recommendations = new List<Recommendation>();
        foreach (var plan in plans)
        {
            if (plan.IsWarmup || workout.IsRecovery)
            {
                recommendations.Add(Keep(plan, plan.IsWarmup
                    ? "Выполните разминку с лёгкой нагрузкой."
                    : "Сохраните лёгкую нагрузку в этом занятии для восстановления.", 0));
                continue;
            }
            var latestSessions = recentByExercise.GetValueOrDefault(plan.ExerciseId);
            if (latestSessions is null || latestSessions.Count == 0)
            {
                recommendations.Add(Keep(plan,
                    "Выполните упражнение и запишите повторы, рабочий вес и запас в каждом подходе.", 0));
                continue;
            }
            if (plan.RepetitionsMax is null || plan.RepsInReserve is null)
            {
                recommendations.Add(Keep(plan,
                    "Укажите верхнюю границу и целевой запас повторений, чтобы оценивать готовность к прибавке.", latestSessions.Count));
                continue;
            }

            var last = latestSessions[0];
            var previousLoad = previousLoads.GetValueOrDefault((last.WorkoutId, plan.ExerciseId));
            if (previousLoad is not null &&
                (previousLoad.Sets > plan.Sets || previousLoad.RepetitionsMax > plan.RepetitionsMax))
            {
                recommendations.Add(Keep(plan,
                    "В этом занятии запланирована меньшая нагрузка. Выполните текущую цель.", latestSessions.Count));
                continue;
            }

            var previousCompletedSets = setsByResult[last.Id]
                .Where(set => set.SetNumber >= 1 && set.SetNumber <= plan.Sets)
                .Select(set => new CompletedSet(set.Repetitions, set.RepsInReserve, set.Weight))
                .ToArray();
            recommendations.Add(Assess(plan, previousCompletedSets, latestSessions.Count));
        }
        return recommendations;
    }

    private static Recommendation Keep(PlannedLoad plan, string reason, int completedSessions) =>
        new(plan.Id, plan.ExerciseId, plan.Name, plan.Sets, plan.Repetitions, plan.Weight,
            plan.Sets, plan.Repetitions, plan.Weight, reason, completedSessions);

    private static Recommendation Assess(PlannedLoad plan, IReadOnlyList<CompletedSet> sets, int completedSessions)
    {
        if (sets.Count != plan.Sets)
            return Keep(plan, "Сначала запишите все запланированные рабочие подходы.", completedSessions);
        if (sets.Any(set => set.RepsInReserve is null))
            return Keep(plan, "Запишите запас повторений для каждого рабочего подхода, чтобы оценить нагрузку.", completedSessions);
        if (sets.Any(set => set.RepsInReserve < plan.RepsInReserve))
            return Keep(plan, "В прошлом занятии запас повторений был ниже цели. Сохраните нагрузку и проверьте технику.", completedSessions);
        if (sets.Any(set => set.Repetitions < plan.RepetitionsMax))
            return Keep(plan, $"При нужном запасе повторов постепенно доведите каждый подход до {plan.RepetitionsMax}.", completedSessions);
        if (plan.IsBodyweight)
            return Keep(plan, "Верхняя граница достигнута с нужным запасом. При необходимости рассмотрите более сложный вариант.", completedSessions);

        var recordedWeight = sets[0].Weight;
        if (recordedWeight is not > 0 || sets.Any(set => set.Weight != recordedWeight))
            return Keep(plan, "Для оценки прибавки запишите один и тот же рабочий вес во всех подходах.", completedSessions);
        if (plan.Weight.HasValue && plan.Weight != recordedWeight)
            return Keep(plan, "Запланированный вес отличается от последнего рабочего веса. Сначала оцените усилие на текущем весе.", completedSessions);

        var increased = Math.Round(recordedWeight.Value * 1.025m, 2, MidpointRounding.AwayFromZero);
        if (increased <= recordedWeight || increased > 999999.99m)
            return Keep(plan, "Цель достигнута. Оцените возможность небольшого шага веса вручную.", completedSessions);
        return new(plan.Id, plan.ExerciseId, plan.Name, plan.Sets, plan.Repetitions, plan.Weight,
            plan.Sets, plan.Repetitions, increased,
            "Верхняя граница достигнута во всех подходах с одинаковым весом и нужным запасом. Добавьте небольшой доступный шаг веса и начните с нижней границы повторений.",
            completedSessions);
    }

    public async Task<object?> PreparationAsync(string userId, int workoutId, CancellationToken ct)
    {
        var workout = await db.WorkoutsForUser(userId).AsNoTracking()
            .Where(w => w.Id == workoutId)
            .Select(w => new { w.Id, w.DurationMinutes, Goal = db.WorkoutPrograms.Where(program => program.Id == w.WorkoutProgramId).Select(program => program.Goal).First() })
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
