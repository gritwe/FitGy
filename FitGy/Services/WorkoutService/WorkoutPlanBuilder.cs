using FitGy.Models;
using static FitGy.Services.ExerciseSelectionService;
using static FitGy.Services.WorkoutGenerationService;

namespace FitGy.Services;

internal sealed class WorkoutPlanBuilder(WorkoutProgressionRules progression)
{
    private enum Focus { Full, Upper, Lower, Push, Pull, Legs, Light }

    private static readonly Pattern[] Press = [Pattern.HorizontalPush, Pattern.VerticalPush];
    private static readonly Pattern[] Pull = [Pattern.HorizontalPull, Pattern.VerticalPull];
    private static readonly Pattern[] Posterior = [Pattern.Hinge, Pattern.Hamstrings];
    private static readonly Pattern[] Lower = [Pattern.Squat, Pattern.Hinge, Pattern.Hamstrings];

    private sealed record DayTemplate(Focus Focus, string Title, Candidate[] Exercises);

    public PreviewResponse Build(TrainingSettings settings, DateOnly startDate, int weeks, int variant, bool deload,
        IReadOnlyList<DateOnly> dates, IReadOnlyList<Candidate> pool, string? preferredScheme = null)
    {
        if (pool.Count == 0)
            throw new GenerationException("В справочнике нет подходящих упражнений для вашего уровня, оборудования и исключений.");

        var level = Level(settings.FitnessLevel)!.Value;
        var weekdays = settings.TrainingDays.ToHashSet();
        var firstWeek = dates.Take(settings.DaysPerWeek).Select(WorkoutSchedulingService.IsoDayOfWeek).ToArray();
        var (scheme, focuses) = BuildScheme(firstWeek, weekdays, level, pool, preferredScheme);
        var uses = new Dictionary<int, int>();
        var volume = new Dictionary<string, double>(StringComparer.Ordinal);
        var templates = new Dictionary<int, DayTemplate>();
        var frequency = new Dictionary<Focus, int>();
        var duration = settings.SessionDurationMinutes;
        for (var index = 0; index < firstWeek.Length; index++)
        {
            var focus = focuses[index];
            var number = frequency[focus] = frequency.GetValueOrDefault(focus) + 1;
            var exercises = SelectExercises(focus, number - 1, level, duration, settings.Goal, variant, pool, uses, volume);
            var title = Title(focus, number, focuses.Count(x => x == focus));
            templates.Add(firstWeek[index], new(focus, title, exercises));
        }
        if (templates.Values.All(x => x.Exercises.Length == 0))
            throw new GenerationException("Подходящие упражнения не удалось распределить по выбранным дням. Проверьте оборудование, уровень и длительность занятий.");

        var warnings = Warnings(templates.Values.ToArray(), settings).ToList();
        if (preferredScheme == "full-body" && weekdays.Any(day => weekdays.Contains(Next(day))))
            warnings.Add("В расписании есть занятия фулбади подряд. Если можете, оставьте между ними день отдыха.");
        var totalDays = weeks * WorkoutSchedulingService.DaysPerWeek;
        var days = new List<PlannedDay>(totalDays);
        var sequence = 0;
        for (var offset = 0; offset < totalDays; offset++)
        {
            var date = startDate.AddDays(offset);
            var week = offset / WorkoutSchedulingService.DaysPerWeek + 1;
            var lighterWeek = deload && week == weeks;
            var phase = lighterWeek ? "Сниженный объём" : week == 1 ? "Подбор нагрузки" : "Двойная прогрессия";
            if (!templates.TryGetValue(WorkoutSchedulingService.IsoDayOfWeek(date), out var template) || template.Exercises.Length == 0)
            {
                days.Add(new(date, offset + 1, "Rest", null, null, [], "Отдых", phase, null));
                continue;
            }
            var light = template.Focus == Focus.Light;
            var exercises = template.Exercises.Select((candidate, index) => Exercise(
                candidate, index, settings.Goal, level, duration, light, lighterWeek)).ToArray();
            var seconds = WarmupMinutes(duration, light) * 60 + template.Exercises.Zip(exercises, (candidate, planned) =>
                EstimateSeconds(candidate, planned.Sets, planned.RepetitionsMax, planned.RestSeconds)).Sum();
            var estimatedMinutes = Math.Clamp((seconds + 299) / 300 * 5, 15, duration);
            var warmup = WarmupText(duration, light);
            days.Add(new(date, offset + 1, "Training", ++sequence, estimatedMinutes, exercises,
                template.Title, light ? "Восстановление" : phase, warmup));
        }

        var byId = pool.ToDictionary(x => x.Id);
        var weeklyVolume = days.Chunk(WorkoutSchedulingService.DaysPerWeek)
            .Select((week, index) => new WeeklyVolume(index + 1, CountVolume(week, byId))).ToArray();
        return new(startDate, startDate.AddDays(totalDays - 1), settings.Goal, sequence, totalDays - sequence,
            days, weeks, variant, scheme, warnings, weeklyVolume, Deload: deload);
    }

    private static (string Scheme, Focus[] Focuses) BuildScheme(int[] days, HashSet<int> weekdays,
        int level, IReadOnlyList<Candidate> pool, string? preferredScheme)
    {
        var canPull = pool.Any(x => Pull.Contains(x.Movement));
        var canPress = pool.Any(x => Press.Contains(x.Movement));
        var canTrainLegs = pool.Any(x => Lower.Contains(x.Movement));
        if (preferredScheme == "full-body")
        {
            if (days.Length > 3) throw new GenerationException("Для фулбади выберите в анкете от одного до трёх дней в неделю.");
            return ("Всё тело", Enumerable.Repeat(Focus.Full, days.Length).ToArray());
        }
        if (preferredScheme == "upper-lower")
        {
            if (days.Length < 2) throw new GenerationException("Для схемы «Верх / низ» выберите хотя бы два дня в неделю.");
            return ("Верх / низ", UpperLower(days.Length));
        }
        if (preferredScheme == "push-pull-legs")
        {
            if (days.Length < 3) throw new GenerationException("Для схемы «Жим / тяга / ноги» выберите хотя бы три дня в неделю.");
            if (!canPull || !canPress || !canTrainLegs)
                throw new GenerationException("Для схемы «Жим / тяга / ноги» нужны доступные упражнения на жим, тягу и ноги. Проверьте оборудование и исключения.");
            return ("Жим / тяга / ноги", PushPullLegs(days.Length));
        }
        if (days.Length >= 6 && level > 0 && canPull && canPress && canTrainLegs)
            return ("Жим / тяга / ноги", PushPullLegs(days.Length));
        if (days.Length >= 4)
            return ("Верх / низ", UpperLower(days.Length));

        bool IsBetweenTrainingDays(int day) => weekdays.Contains(Previous(day)) && weekdays.Contains(Next(day));
        if (days.Length == 3 && days.Any(IsBetweenTrainingDays))
        {
            return ("Всё тело + восстановление",
                days.Select(day => IsBetweenTrainingDays(day) ? Focus.Light : Focus.Full).ToArray());
        }
        var focuses = days.Select(day =>
        {
            if (weekdays.Contains(Next(day))) return Focus.Upper;
            return weekdays.Contains(Previous(day)) ? Focus.Lower : Focus.Full;
        }).ToArray();
        return (focuses.All(x => x == Focus.Full) ? "Всё тело" : "Смешанная схема", focuses);
    }

    private static Focus[] UpperLower(int days) => days switch
    {
        2 => [Focus.Upper, Focus.Lower],
        3 => [Focus.Upper, Focus.Lower, Focus.Light],
        4 => [Focus.Upper, Focus.Lower, Focus.Upper, Focus.Lower],
        5 => [Focus.Upper, Focus.Lower, Focus.Light, Focus.Upper, Focus.Lower],
        6 => [Focus.Upper, Focus.Lower, Focus.Light, Focus.Upper, Focus.Lower, Focus.Light],
        _ => [Focus.Upper, Focus.Lower, Focus.Light, Focus.Upper, Focus.Lower, Focus.Light, Focus.Light]
    };

    private static Focus[] PushPullLegs(int days) => days switch
    {
        3 => [Focus.Push, Focus.Pull, Focus.Legs],
        4 => [Focus.Push, Focus.Pull, Focus.Legs, Focus.Light],
        5 => [Focus.Push, Focus.Pull, Focus.Light, Focus.Legs, Focus.Light],
        6 => [Focus.Push, Focus.Pull, Focus.Legs, Focus.Push, Focus.Pull, Focus.Legs],
        _ => [Focus.Push, Focus.Pull, Focus.Legs, Focus.Light, Focus.Push, Focus.Pull, Focus.Legs]
    };

    private static int Previous(int day) => day == 1 ? 7 : day - 1;
    private static int Next(int day) => day == 7 ? 1 : day + 1;

    private static string Title(Focus focus, int number, int total)
    {
        var label = focus switch
        {
            Focus.Full => "Всё тело", Focus.Upper => "Верх тела", Focus.Lower => "Низ тела",
            Focus.Push => "Жимовые мышцы", Focus.Pull => "Тяговые мышцы",
            Focus.Legs => "Ноги", _ => "Лёгкая тренировка"
        };
        return total == 1 || focus == Focus.Light ? label : $"{label} · {"ABC"[number - 1]}";
    }

    private static Pattern[][] Slots(Focus focus, int style)
    {
        var firstPull = style == 1 ? Pattern.VerticalPull : Pattern.HorizontalPull;
        var secondPull = firstPull == Pattern.VerticalPull ? Pattern.HorizontalPull : Pattern.VerticalPull;
        var firstLower = style == 1 ? Posterior : [Pattern.Squat, Pattern.Hinge, Pattern.Hamstrings];
        var secondLower = style == 1 ? new[] { Pattern.Squat } : Posterior;
        return focus switch
        {
            Focus.Full when style == 1 => [Press, firstLower, [firstPull, secondPull], secondLower,
                [Pattern.Core], [Pattern.Biceps, Pattern.Triceps], [Pattern.Shoulders, Pattern.Chest, Pattern.BackSupport]],
            Focus.Full when style == 2 => [[firstPull, secondPull], Press, firstLower, secondLower,
                [Pattern.Shoulders, Pattern.Chest, Pattern.BackSupport], [Pattern.Core], [Pattern.Calves]],
            Focus.Full => [firstLower, [firstPull, secondPull], Press, secondLower,
                [Pattern.Shoulders, Pattern.Chest, Pattern.BackSupport], [Pattern.Core], [Pattern.Calves, Pattern.Biceps, Pattern.Triceps]],
            Focus.Upper => [Press, [firstPull, secondPull], [Pattern.VerticalPush], [secondPull], [Pattern.Shoulders, Pattern.Chest], [Pattern.Biceps], [Pattern.Triceps], [Pattern.Core]],
            Focus.Lower or Focus.Legs => [firstLower, secondLower, [Pattern.Hamstrings], [Pattern.Squat], [Pattern.Calves], [Pattern.Core], [Pattern.BackSupport]],
            Focus.Push => [Press, [Pattern.VerticalPush], [Pattern.Chest], [Pattern.Shoulders], [Pattern.Triceps]],
            Focus.Pull => [[firstPull, secondPull], [secondPull], [Pattern.BackSupport], [Pattern.Biceps], [Pattern.Core]],
            _ => [[Pattern.Core], [Pattern.BackSupport], [Pattern.Hinge]]
        };
    }

    private Candidate[] SelectExercises(Focus focus, int style, int level, int duration, string goal,
        int variant, IReadOnlyList<Candidate> pool, Dictionary<int, int> uses, Dictionary<string, double> volume)
    {
        var light = focus == Focus.Light;
        var remaining = (duration - WarmupMinutes(duration, light)) * 60;
        var limit = light ? 3 : level == 0 ? 6 : 8;
        var groupLimit = level == 0 ? 8 : level == 1 ? 15 : 18;
        var selected = new List<Candidate>(limit);
        foreach (var slot in Slots(focus, style))
        {
            if (selected.Count == limit) break;
            var primary = selected.Count < 2;
            var options = pool.Where(candidate => Array.IndexOf(slot, candidate.Movement) >= 0 &&
                    !selected.Contains(candidate) && (!light || candidate.Difficulty == 0))
                .Select(candidate =>
                {
                    var dose = progression.For(goal, level, candidate, primary, light, false, duration <= 25);
                    return (candidate, dose, seconds: EstimateSeconds(candidate, dose.Sets, dose.RepetitionsMax, dose.RestSeconds));
                })
                .Where(option => option.seconds <= remaining && (light || option.candidate.PrimaryGroups.All(group =>
                    volume.GetValueOrDefault(group) + option.dose.Sets <= groupLimit)))
                .OrderBy(option => Array.IndexOf(slot, option.candidate.Movement))
                .ThenBy(option => uses.GetValueOrDefault(option.candidate.Id))
                .ThenBy(option => goal is "strength" or "muscle-gain" && option.candidate.HasExternalLoad ? 0 : 1)
                .ThenBy(option => level == 0 ? option.candidate.Difficulty : Math.Abs(level - option.candidate.Difficulty - 1))
                .ThenBy(option => option.candidate.Id)
                .ToArray();
            if (options.Length == 0) continue;

            var best = options[0].candidate;
            var similar = options.TakeWhile(option => option.candidate.Movement == best.Movement &&
                uses.GetValueOrDefault(option.candidate.Id) == uses.GetValueOrDefault(best.Id) &&
                option.candidate.HasExternalLoad == best.HasExternalLoad &&
                option.candidate.Difficulty == best.Difficulty).ToArray();
            var chosen = similar[variant % similar.Length];
            selected.Add(chosen.candidate);
            remaining -= chosen.seconds;
            if (light) continue;
            uses[chosen.candidate.Id] = uses.GetValueOrDefault(chosen.candidate.Id) + 1;
            foreach (var group in chosen.candidate.PrimaryGroups)
                volume[group] = volume.GetValueOrDefault(group) + chosen.dose.Sets;
            foreach (var group in chosen.candidate.SecondaryGroups)
                volume[group] = volume.GetValueOrDefault(group) + chosen.dose.Sets * 0.5;
        }
        return selected.ToArray();
    }

    private PlannedExercise Exercise(Candidate candidate, int index, string goal, int level, int duration, bool light, bool lighterWeek)
    {
        var dose = progression.For(goal, level, candidate, index < 2, light, lighterWeek, duration <= 25);
        var notes = candidate.IsUnilateral ? "Повторения указаны на каждую сторону." : null;
        return new(candidate.Id, candidate.Name, index + 1, dose.Sets, dose.Repetitions,
            dose.RestSeconds, null, false, dose.RepetitionsMax, dose.RepsInReserve, Label(candidate.Movement), notes);
    }

    private static int EstimateSeconds(Candidate candidate, int sets, int repetitions, int rest) =>
        60 + sets * repetitions * 3 * (candidate.IsUnilateral ? 2 : 1) + (sets - 1) * rest;

    private static int WarmupMinutes(int duration, bool light) => light ? 4 : duration <= 25 ? 5 : duration < 45 ? 8 : 10;

    private static string WarmupText(int duration, bool light) => light
        ? "Около 4 мин лёгкого движения. Выполняйте упражнения спокойно, с запасом."
        : $"Около {WarmupMinutes(duration, light)} мин: лёгкое движение, затем 1–2 пробных подхода первого упражнения с меньшей нагрузкой.";

    private static string[] Warnings(DayTemplate[] templates, TrainingSettings settings)
    {
        var warnings = new List<string>();
        var working = templates.Where(x => x.Focus != Focus.Light).SelectMany(x => x.Exercises).ToArray();
        if (templates.Any(x => x.Exercises.Length == 0))
            warnings.Add("Для части выбранных дней подходящих упражнений не хватило. Эти даты оставлены для отдыха.");
        if (!working.Any(x => Pull.Contains(x.Movement)))
            warnings.Add("В силовых занятиях нет тяги для спины. Проверьте доступное оборудование, время и уровень подготовки.");
        if (!working.Any(x => Press.Contains(x.Movement)) || !working.Any(x => Lower.Contains(x.Movement)))
            warnings.Add("Силовые занятия не охватывают все основные группы мышц. Проверьте оборудование, уровень и время.");
        if (settings.DaysPerWeek == 1)
            warnings.Add("План рассчитан на одно занятие в неделю. При возможности распределите силовую нагрузку между двумя днями.");
        if (settings.DaysPerWeek == 7)
            warnings.Add("Вы выбрали все дни недели. Оставляйте полноценный отдых, если накапливается усталость.");
        if (settings.Goal == "strength" && working.All(x => !x.HasExternalLoad))
            warnings.Add("План развивает силу с собственным весом. Для прогрессии сопротивления понадобится подходящий инвентарь.");
        if (settings.SessionDurationMinutes < 30)
            warnings.Add("В коротких занятиях приоритет у основных движений. Часть дополнительных упражнений может не поместиться.");
        return warnings.ToArray();
    }

    private static GroupVolume[] CountVolume(PlannedDay[] days, IReadOnlyDictionary<int, Candidate> candidates)
    {
        var totals = new Dictionary<string, (int Direct, int Indirect, int Exposures)>(StringComparer.Ordinal);
        foreach (var day in days.Where(day => day.Phase != "Восстановление"))
        {
            var touched = new HashSet<string>(StringComparer.Ordinal);
            foreach (var exercise in day.Exercises)
            {
                var candidate = candidates[exercise.ExerciseId];
                foreach (var group in candidate.PrimaryGroups)
                {
                    var current = totals.GetValueOrDefault(group);
                    totals[group] = (current.Direct + exercise.Sets, current.Indirect, current.Exposures);
                    touched.Add(group);
                }
                foreach (var group in candidate.SecondaryGroups)
                {
                    var current = totals.GetValueOrDefault(group);
                    totals[group] = (current.Direct, current.Indirect + exercise.Sets, current.Exposures);
                    touched.Add(group);
                }
            }
            foreach (var group in touched)
            {
                var (direct, indirect, exposures) = totals[group];
                totals[group] = (direct, indirect, exposures + 1);
            }
        }
        return totals.OrderByDescending(group => group.Value.Direct).ThenBy(group => group.Key)
            .Select(group => new GroupVolume(group.Key, group.Value.Direct, group.Value.Indirect, group.Value.Exposures)).ToArray();
    }
}
