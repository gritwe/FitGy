using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class ExerciseSelectionService(FitGyDbContext context)
{
    public sealed record Candidate(int Id, string Name, int MuscleGroupId, int Difficulty);

    internal static int? Level(string value) => Normalize(value) switch
    {
        "beginner" or "начальный" or "новичок" => 0,
        "intermediate" or "средний" => 1,
        "advanced" or "продвинутый" => 2,
        _ => null
    };

    internal static string Normalize(string value) => value.Trim().ToLowerInvariant().Replace('ё', 'е');

    internal static bool HasEquipment(bool bodyweight, IReadOnlyCollection<int> required, IReadOnlySet<int> available) =>
        (bodyweight || required.Count > 0) && required.All(available.Contains);

    public async Task<IReadOnlyList<Candidate>> GetCandidatesAsync(TrainingSettings settings, CancellationToken ct)
    {
        var exclusions = settings.ExcludedExerciseIds.ToHashSet();
        var equipmentIds = settings.EquipmentIds ?? [];
        var allowedEquipment = equipmentIds.ToHashSet();
        var maxDifficulty = Level(settings.FitnessLevel) ?? 0;
        var exercises = await context.Exercises.AsNoTracking()
            .Where(e => e.Status.ToLower() == "active")
            .OrderBy(e => e.Id).ToListAsync(ct);

        var activeIds = exercises.Select(exercise => exercise.Id).ToArray();
        var equipmentLinks = await context.ExerciseEquipments.AsNoTracking()
            .Where(link => activeIds.Contains(link.ExerciseId)).ToListAsync(ct);
        var equipmentByExercise = equipmentLinks.ToLookup(link => link.ExerciseId, link => link.EquipmentId);
        var groups = await (
            from link in context.ExerciseMuscles
            join muscle in context.Muscles on link.MuscleId equals muscle.Id
            where activeIds.Contains(link.ExerciseId) && link.IsPrimary
            group muscle by link.ExerciseId into matches
            select new { ExerciseId = matches.Key, GroupId = matches.Min(m => m.MuscleGroupId) }
        ).ToDictionaryAsync(row => row.ExerciseId, row => row.GroupId, ct);

        var candidates = new List<Candidate>();
        foreach (var exercise in exercises)
        {
            if (exclusions.Contains(exercise.Id))
                continue;

            var difficulty = Level(exercise.DifficultyLevel);
            if (difficulty == null || difficulty > maxDifficulty)
                continue;

            var required = equipmentByExercise[exercise.Id].ToArray();
            if (!HasEquipment(exercise.IsBodyweight, required, allowedEquipment))
                continue;

            if (groups.TryGetValue(exercise.Id, out var groupId))
                candidates.Add(new Candidate(exercise.Id, exercise.Name, groupId, difficulty.Value));
        }
        return candidates;
    }
}