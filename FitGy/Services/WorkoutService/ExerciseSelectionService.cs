using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class ExerciseSelectionService(FitGyDbContext context)
{
    public enum Pattern
    {
        Squat, Hinge, HorizontalPush, VerticalPush, HorizontalPull, VerticalPull,
        Hamstrings, Chest, Shoulders, Biceps, Triceps, Calves, Core, BackSupport
    }

    public sealed record Candidate(int Id, string Name, Pattern Movement, int Difficulty,
        bool HasExternalLoad, string[] PrimaryGroups, string[] SecondaryGroups, bool IsUnilateral);

    internal static int? Level(string value) => Normalize(value) switch
    {
        "beginner" or "начальный" or "новичок" => 0,
        "intermediate" or "средний" => 1,
        "advanced" or "продвинутый" => 2,
        _ => null
    };

    internal static string Normalize(string value) => value.Trim().ToLowerInvariant().Replace('ё', 'е');

    internal static HashSet<string> ReadExclusions(IEnumerable<string> restrictions, bool requireAll = true)
    {
        const string prefix = "исключить:";
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var restriction in restrictions.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            var value = Normalize(restriction);
            var name = value.StartsWith(prefix, StringComparison.Ordinal) ? value[prefix.Length..].Trim() : "";
            if (name.Length == 0 && !requireAll) continue;
            if (name.Length == 0)
                throw new GenerationException("В анкете есть ограничения, которые нужно учесть вручную. Для исключения конкретного упражнения укажите «Исключить: точное название из справочника».");
            result.Add(name);
        }
        return result;
    }

    internal static bool HasEquipment(bool bodyweight, IReadOnlyCollection<int> required, IReadOnlySet<int> available) =>
        (bodyweight || required.Count > 0) && required.All(available.Contains);

    public async Task<IReadOnlyList<Candidate>> GetCandidatesAsync(TrainingSettings settings, CancellationToken ct)
    {
        var exclusions = ReadExclusions(settings.Restrictions ?? []);
        var equipmentIds = settings.EquipmentIds ?? [];
        var allowedEquipment = equipmentIds.ToHashSet();
        var equipmentNames = await context.Equipments.AsNoTracking()
            .Where(x => equipmentIds.Contains(x.Id)).Select(x => x.Name).ToListAsync(ct);
        var hasBench = equipmentNames.Any(x => Normalize(x) == "тренировочная скамья");
        var maxDifficulty = Level(settings.FitnessLevel) ?? 0;
        var exercises = await context.Exercises.AsNoTracking()
            .Where(e => e.Status.ToLower() == "active")
            .OrderBy(e => e.Id).ToListAsync(ct);

        var activeIds = exercises.Select(exercise => exercise.Id).ToArray();
        var equipmentLinks = await context.ExerciseEquipments.AsNoTracking()
            .Where(link => activeIds.Contains(link.ExerciseId)).ToListAsync(ct);
        var equipmentByExercise = equipmentLinks.ToLookup(link => link.ExerciseId, link => link.EquipmentId);
        var muscleLinks = await (from link in context.ExerciseMuscles.AsNoTracking()
                                 join muscle in context.Muscles on link.MuscleId equals muscle.Id
                                 join muscleGroup in context.MuscleGroups on muscle.MuscleGroupId equals muscleGroup.Id
                                 where activeIds.Contains(link.ExerciseId)
                                 select new { link.ExerciseId, Muscle = new MuscleGroupLink(link.IsPrimary, muscle.Name, muscleGroup.Name) })
            .ToListAsync(ct);
        var musclesByExercise = muscleLinks.ToLookup(link => link.ExerciseId, link => link.Muscle);

        if (exclusions.Count > 0 && exclusions.Except(exercises.Select(e => Normalize(e.Name))).Any())
            throw new GenerationException("Упражнение из списка исключений не найдено среди активных. Проверьте написание по справочнику.");

        var candidates = new List<Candidate>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var exercise in exercises)
        {
            var name = Normalize(exercise.Name);
            if (exclusions.Contains(name) || Level(exercise.DifficultyLevel) is not int difficulty || difficulty > maxDifficulty ||
                !HasEquipment(exercise.IsBodyweight, equipmentByExercise[exercise.Id].ToArray(), allowedEquipment) ||
                !hasBench && NeedsBench(name))
                continue;

            var primary = GetGroups(musclesByExercise[exercise.Id], primary: true);
            if (primary.Length == 0 || Classify(exercise, name, primary) is not Pattern movement ||
                !names.Add(CanonicalName(name)))
                continue;

            var secondary = GetGroups(musclesByExercise[exercise.Id], primary: false);
            if (movement is Pattern.HorizontalPull or Pattern.VerticalPull && !primary.Contains("Спина"))
            {
                secondary = secondary.Concat(primary).Where(group => group != "Спина").Distinct().Order().ToArray();
                primary = ["Спина"];
            }
            candidates.Add(new(exercise.Id, exercise.Name, movement, difficulty,
                !exercise.IsBodyweight && !name.Contains("подтягиван") && !name.Contains("отжиман"),
                primary, secondary.Except(primary).ToArray(),
                name.Contains("одной рук") || name.Contains("поочеред") || name.Contains("выпад") ||
                name.Contains("противоположн") || name.Contains("птица-собака") || name.Contains("мертвый жук")));
        }
        return candidates;
    }

    internal static string CanonicalName(string name) => Normalize(name) switch
    {
        "ягодичный мостик" => "ягодичный мост",
        "приседания со своим весом" or "приседания с собственным весом" => "приседание с собственным весом",
        "скручивания на пресс" => "скручивание лежа",
        "тяга гантели к поясу одной рукой" => "тяга гантели одной рукой с опорой",
        "подъем гантелей на бицепс" => "сгибание рук с гантелями стоя",
        "разведение рук с гантелями в наклоне" => "махи гантелями в наклоне",
        var normalized => normalized
    };

    private sealed record MuscleGroupLink(bool IsPrimary, string Name, string GroupName);

    private static string[] GetGroups(IEnumerable<MuscleGroupLink> muscles, bool primary) => muscles
        .Where(link => link.IsPrimary == primary)
        .Select(link => Normalize(link.Name) switch
        {
            var name when name.Contains("четырехглав") => "Квадрицепсы",
            var name when name.Contains("задней поверхности бедра") || name.Contains("двуглавая мышца бедра") => "Задняя поверхность бедра",
            var name when name.Contains("двуглавая мышца плеча") => "Бицепс",
            var name when name.Contains("трехглавая мышца плеча") => "Трицепс",
            _ => link.GroupName.Trim()
        })
        .Where(name => name.Length > 0)
        .Distinct(StringComparer.Ordinal).Order().ToArray();

    private static bool NeedsBench(string name) =>
        name.Contains("скам") || name == "жим штанги лежа" || name == "болгарские выпады" ||
        name is "пуловер с гантелей" or "французский жим лежа" or "французский жим с гантелями лежа" or
            "жим гантелей сидя" or "жим штанги сидя";

    private static Pattern? Classify(Exercise exercise, string name, string[] groups)
    {
        if (name.Contains("за голову") || name.Contains("прыж") || name.Contains("хлопк") ||
            name.Contains("берпи") || name.Contains("стойке на руках") || name.Contains("планка") ||
            name.Contains("подтягивания с весом") || name.Contains("одной руке") && name.Contains("отжиман"))
            return null;

        return Normalize(exercise.MovementType) switch
        {
            "squat" or "lunge" => Pattern.Squat,
            "hinge" or "hip-extension" => Pattern.Hinge,
            "push" => groups.Contains("Плечи") ? Pattern.VerticalPush : Pattern.HorizontalPush,
            "pull" when name.Contains("к подбородку") => Pattern.Shoulders,
            "pull" when !name.Contains("австралийск") &&
                (name.Contains("подтягиван") || name.Contains("верхнего блока")) => Pattern.VerticalPull,
            "pull" => Pattern.HorizontalPull,
            "elbow-flexion" when groups.Contains("Бицепс") || groups.Contains("Руки") => Pattern.Biceps,
            "elbow-extension" => Pattern.Triceps,
            "ankle-extension" => Pattern.Calves,
            "trunk-flexion" or "core-stability" => Pattern.Core,
            "back-extension" => Pattern.BackSupport,
            "accessory" when name.Contains("сгибания ног") => Pattern.Hamstrings,
            "accessory" when groups.Contains("Плечи") => Pattern.Shoulders,
            "accessory" when groups.Contains("Грудь") => Pattern.Chest,
            "accessory" when groups.Contains("Живот") => Pattern.Core,
            _ => null
        };
    }

    public static string Label(Pattern pattern) => pattern switch
    {
        Pattern.Squat => "Приседания и выпады",
        Pattern.Hinge => "Разгибание в тазобедренном суставе",
        Pattern.HorizontalPush => "Горизонтальный жим",
        Pattern.VerticalPush => "Вертикальный жим",
        Pattern.HorizontalPull => "Горизонтальная тяга",
        Pattern.VerticalPull => "Вертикальная тяга",
        Pattern.Hamstrings => "Задняя поверхность бедра",
        Pattern.Chest => "Изоляция груди",
        Pattern.Shoulders => "Плечи",
        Pattern.Biceps => "Бицепс",
        Pattern.Triceps => "Трицепс",
        Pattern.Calves => "Икры",
        Pattern.Core => "Корпус",
        _ => "Разгибатели спины"
    };

    public static bool IsCompound(Pattern pattern) => pattern is Pattern.Squat or Pattern.Hinge or
        Pattern.HorizontalPush or Pattern.VerticalPush or Pattern.HorizontalPull or Pattern.VerticalPull;
}
