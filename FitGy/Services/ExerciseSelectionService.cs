using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

/// <summary>Выбирает только размеченные упражнения с совместимым оборудованием.</summary>
public sealed class ExerciseSelectionService(FitGyDbContext context)
{
    public sealed record Candidate(int Id, string Name, int PrimaryMuscleId);

    public async Task<IReadOnlyList<Candidate>> GetCandidatesAsync(TrainingSettings settings, CancellationToken ct)
    {
        var allowedEquipment = (settings.EquipmentIds ?? []).ToHashSet();
        var exercises = await context.Exercises.AsNoTracking()
            .Include(e => e.ExerciseMuscles)
            .Include(e => e.ExerciseEquipments)
            .Where(e => e.Status.ToLower() == "active")
            .OrderBy(e => e.Id)
            .ToListAsync(ct);

        var candidates = new List<Candidate>();
        foreach (var exercise in exercises)
        {
            if (exercise.ExerciseEquipments.Any(x => !allowedEquipment.Contains(x.EquipmentId)))
                continue;

            // Пустая связь с оборудованием допустима для упражнений с собственным весом.
            // Если явно перечислено оборудование, оно всё должно быть доступно.
            if (allowedEquipment.Count == 0 && !exercise.IsBodyweight)
                continue;

            var primary = exercise.ExerciseMuscles.Where(x => x.IsPrimary)
                .OrderBy(x => x.MuscleId).FirstOrDefault();
            if (primary is null) continue;
            candidates.Add(new Candidate(exercise.Id, exercise.Name, primary.MuscleId));
        }
        return candidates;
    }

    public IReadOnlyList<Candidate> Select(IReadOnlyList<Candidate> pool, int count, int workoutIndex)
    {
        if (pool.Count < count) return [];

        // Ротация по основной мышце: разнообразие при повторных тренировках.
        var groups = pool.GroupBy(x => x.PrimaryMuscleId)
            .OrderBy(x => x.Key)
            .Select(g => g.OrderBy(x => x.Id).ToList())
            .ToArray();
        var chosen = new List<Candidate>(count);
        var used = new HashSet<int>();
        for (var pass = 0; chosen.Count < count && pass < pool.Count; pass++)
        {
            for (var i = 0; i < groups.Length && chosen.Count < count; i++)
            {
                var group = groups[(i + workoutIndex) % groups.Length];
                var candidate = group[(workoutIndex + pass) % group.Count];
                if (used.Add(candidate.Id)) chosen.Add(candidate);
            }
        }
        // Если ротация по группам оставила пробелы — заполняем уникальными кандидатами.
        foreach (var candidate in pool.Skip(workoutIndex % pool.Count).Concat(pool.Take(workoutIndex % pool.Count)))
        {
            if (chosen.Count == count) break;
            if (used.Add(candidate.Id)) chosen.Add(candidate);
        }
        return chosen;
    }
}
