using FitGy.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace FitGy.Data;

public sealed class StarterExerciseCatalog(FitGyDbContext db, IWebHostEnvironment environment)
{
    public sealed record Report(int Exercises, int Mappings);
    private sealed record Target(string Key, string Name, string Group, string Location, string? LatinName = null);
    private sealed record Entry(string Name, string Description, string Technique, string Level,
        string Movement, string Primary, string[] Secondary, string[] Equipment);

    private static readonly Target[] Targets =
    [
        new("quads", "Четырёхглавая мышца бедра", "Бёдра", "Передняя поверхность бедра"),
        new("glute", "Большая ягодичная мышца", "Ягодицы", "Задняя поверхность таза", "Musculus gluteus maximus"),
        new("calf", "Икроножная мышца", "Голени", "Задняя поверхность голени", "Musculus gastrocnemius"),
        new("chest", "Большая грудная мышца", "Грудь", "Передняя поверхность грудной клетки", "Musculus pectoralis major"),
        new("triceps", "Трёхглавая мышца плеча", "Руки", "Задняя поверхность плеча", "Musculus triceps brachii"),
        new("biceps", "Двуглавая мышца плеча", "Руки", "Передняя поверхность плеча", "Musculus biceps brachii"),
        new("abs", "Прямая мышца живота", "Живот", "Передняя брюшная стенка", "Musculus rectus abdominis"),
        new("erectors", "Мышца, выпрямляющая позвоночник", "Спина", "Вдоль позвоночника"),
        new("lats", "Широчайшая мышца спины", "Спина", "Нижняя и боковая части спины"),
        new("delts", "Дельтовидная мышца", "Плечи", "Плечевой сустав", "Musculus deltoideus"),
        new("forearms", "Сгибатели кисти и пальцев", "Предплечья", "Передняя поверхность предплечья"),
        new("neck", "Мышцы шеи", "Шея", "Шейный отдел"),
        new("hamstring", "Мышцы задней поверхности бедра", "Бёдра", "Задняя поверхность бедра"),
        new("traps", "Трапециевидная мышца", "Спина", "Верхняя часть спины"),
        new("oblique", "Косые мышцы живота", "Живот", "Боковая брюшная стенка")
    ];

    private static readonly Entry[] Entries =
    [
        new("Приседание с собственным весом", "Сгибание и разгибание ног из положения стоя.",
            "Поставьте стопы удобно и устойчиво. Отведите таз назад и плавно согните колени по направлению носков. Опускайтесь до управляемой глубины, затем встаньте, сохраняя опору всей стопой.",
            "beginner", "squat", "quads", ["glute"], []),
        new("Отжимание с колен", "Вариант отжимания от пола с опорой на колени.",
            "Поставьте ладони чуть шире плеч. Удерживая корпус от головы до колен на одной линии, опустите грудь между ладонями и плавно выпрямите руки.",
            "beginner", "push", "chest", ["triceps"], []),
        new("Отжимание от стены", "Жим с собственным весом в положении стоя у стены.",
            "Упритесь ладонями в стену на высоте груди. Согните локти и приблизьте корпус к стене, сохраняя спину ровной. Оттолкнитесь до исходного положения.",
            "beginner", "push", "chest", ["triceps"], []),
        new("Ягодичный мост", "Подъём таза лёжа с обеими стопами на полу.",
            "Лягте на спину, согните колени и поставьте стопы на пол. Поднимите таз за счёт разгибания бёдер, удерживая рёбра и таз под контролем. Плавно опуститесь.",
            "beginner", "hip-extension", "glute", [], []),
        new("Подъём на носки стоя", "Подъём пяток двумя ногами. Для устойчивости можно слегка опереться на стену.",
            "Встаньте устойчиво и медленно поднимите пятки. Распределяйте опору по передней части обеих стоп и плавно опускайте пятки.",
            "beginner", "ankle-extension", "calf", [], []),
        new("Скручивание лёжа", "Контролируемое движение верхней части корпуса.",
            "Лягте на спину, согните колени и поставьте стопы на пол. На выдохе приблизьте рёбра к тазу, немного приподняв плечи. Держите шею расслабленной и опускайтесь плавно.",
            "beginner", "trunk-flexion", "abs", [], []),
        new("Мёртвый жук лёжа", "Упражнение на контроль корпуса при движении руки и противоположной ноги.",
            "Лягте на спину, поднимите руки и согнутые ноги. Плавно отведите одну руку и противоположную ногу, сохраняя положение таза. Вернитесь в исходное положение и смените сторону.",
            "beginner", "core-stability", "abs", [], []),
        new("Подъём противоположных руки и ноги лёжа", "Упражнение для мышц спины с поочерёдной работой сторон.",
            "Лягте на живот и вытяните руки. Слегка поднимите одну руку и противоположную ногу, сохраняя таз на полу. Опустите их под контролем и повторите на другой стороне.",
            "beginner", "back-extension", "erectors", ["glute"], []),
        new("Птица-собака", "Удержание корпуса в положении на четвереньках.",
            "Поставьте кисти под плечи, колени под бёдра. Вытяните противоположные руку и ногу, сохраняя таз и плечи параллельно полу. Вернитесь и смените сторону.",
            "intermediate", "core-stability", "erectors", ["glute", "abs"], []),
        new("Сгибание рук с гантелями стоя", "Сгибание рук в локтях с лёгкими гантелями.",
            "Держите гантели по бокам и сохраняйте локти рядом с корпусом. Поднимите гантели движением в локтях, затем плавно опустите их.",
            "beginner", "elbow-flexion", "biceps", [], ["Гантели"]),
        new("Тяга гантели одной рукой с опорой", "Тяга гантели с опорой рукой и коленом на скамью.",
            "Опирайтесь на скамью кистью и коленом одной стороны. Другой рукой подтяните гантель к нижним рёбрам, удерживая корпус от поворота, и опустите её под контролем.",
            "intermediate", "pull", "lats", ["biceps"], ["Гантели", "Тренировочная скамья"])
    ];

    public async Task<Report> SeedAsync(CancellationToken cancellationToken = default)
    {
        var webRoot = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        await using var catalog = File.OpenRead(Path.Combine(webRoot, "catalog", "exercises.json"));
        var imported = await JsonSerializer.DeserializeAsync<Entry[]>(catalog, JsonSerializerOptions.Web, cancellationToken)
            ?? throw new InvalidDataException("Справочник упражнений пуст.");
        var entries = Entries.Concat(imported).ToArray();
        var anatomicalParts = await MuscleModelCatalog.LoadAsync(webRoot, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(501, 110826)", cancellationToken);

        var groups = new Dictionary<string, MuscleGroup>(StringComparer.Ordinal);
        var muscles = new Dictionary<string, Muscle>(StringComparer.Ordinal);
        foreach (var target in Targets)
        {
            if (!groups.TryGetValue(target.Group, out var group))
            {
                group = await db.MuscleGroups.SingleOrDefaultAsync(g => g.Name == target.Group, cancellationToken);
                if (group is null)
                {
                    group = new MuscleGroup { Name = target.Group, Description = $"Мышцы области «{target.Group}».", Location = target.Group };
                    db.MuscleGroups.Add(group);
                }
                groups.Add(target.Group, group);
            }

            var muscle = await db.Muscles.SingleOrDefaultAsync(m =>
                m.Name == target.Name && m.MuscleGroup.Name == target.Group, cancellationToken);
            if (muscle is null)
            {
                muscle = new Muscle
                {
                    Name = target.Name,
                    MuscleGroup = group,
                    Location = target.Location,
                    Description = target.LatinName ?? target.Location
                };
                db.Muscles.Add(muscle);
            }
            muscles.Add(target.Key, muscle);
        }

        var equipment = new Dictionary<string, Equipment>(StringComparer.Ordinal);
        foreach (var name in entries.SelectMany(e => e.Equipment).Distinct(StringComparer.Ordinal))
        {
            var item = await db.Equipments.SingleOrDefaultAsync(e => e.Name == name, cancellationToken);
            if (item is null)
            {
                item = new Equipment { Name = name, Description = $"Инвентарь для силовых упражнений: {name.ToLowerInvariant()}.", Type = "Силовое оборудование" };
                db.Equipments.Add(item);
            }
            equipment.Add(name, item);
        }

        var exerciseCount = 0;
        var existing = (await db.Exercises.OrderBy(exercise => exercise.Id).ToListAsync(cancellationToken))
            .ToLookup(exercise => NormalizeName(exercise.Name));
        var names = existing.Select(group => group.Key).ToHashSet();
        foreach (var entry in entries)
        {
            var key = NormalizeName(entry.Name);
            var previous = existing[key].FirstOrDefault();
            if (previous is not null)
            {
                if (string.IsNullOrWhiteSpace(previous.Description)) previous.Description = entry.Description;
                if (string.IsNullOrWhiteSpace(previous.ExecutionTechnique)) previous.ExecutionTechnique = entry.Technique;
            }
            if (!names.Add(key))
                continue;
            var exercise = new Exercise
            {
                Name = entry.Name,
                Description = entry.Description,
                ExecutionTechnique = entry.Technique,
                DifficultyLevel = entry.Level,
                Status = "active",
                MovementType = entry.Movement,
                LoadType = entry.Equipment.Length == 0 ? "bodyweight" : "external",
                IsBodyweight = entry.Equipment.Length == 0,
                ExerciseMuscles = [new ExerciseMuscle { Muscle = muscles[entry.Primary], IsPrimary = true }],
                ExerciseEquipments = entry.Equipment.Select(name => new ExerciseEquipment { Equipment = equipment[name] }).ToList()
            };
            foreach (var secondary in entry.Secondary)
                exercise.ExerciseMuscles.Add(new ExerciseMuscle { Muscle = muscles[secondary], IsPrimary = false });
            db.Exercises.Add(exercise);
            exerciseCount++;
        }

        var musclesByLatin = Targets.Where(target => target.LatinName != null)
            .ToDictionary(target => target.LatinName!, target => muscles[target.Key], StringComparer.OrdinalIgnoreCase);
        var existingMappings = (await db.MuscleModelMappings.AsNoTracking()
            .Select(mapping => mapping.ObjectName).ToListAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);
        var mappingCount = 0;
        foreach (var part in anatomicalParts)
        {
            if (!musclesByLatin.TryGetValue(part.NameLatin, out var muscle) || !existingMappings.Add(part.ObjectName))
                continue;
            db.MuscleModelMappings.Add(new MuscleModelMapping { ObjectName = part.ObjectName, Muscle = muscle });
            mappingCount++;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(exerciseCount, mappingCount);
    }

    private static string NormalizeName(string name) => name.Trim().ToLowerInvariant().Replace('ё', 'е');
}
