using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

public sealed class WorkoutRecoveryService(FitGyDbContext db, WorkoutEditingService editing)
{
    public sealed record MissedWorkout(int WorkoutId, int ProgramId, DateOnly OriginalDate,
        DateOnly? SuggestedDate, string Reason);

    public async Task<IReadOnlyList<MissedWorkout>> GetMissedAsync(string userId, DateOnly asOf, CancellationToken ct)
    {
        var workouts = await (from w in db.Workouts.AsNoTracking()
                              join program in db.WorkoutPrograms on w.WorkoutProgramId equals program.Id
                              where program.UserId == userId && !program.IsArchived &&
                                  (w.Status == "Skipped" || w.Status == "Planned" && w.Date < asOf) &&
                                  !db.WorkoutSessions.Any(s => s.WorkoutId == w.Id) &&
                                  !db.WorkoutResults.Any(r => r.WorkoutId == w.Id)
                              orderby w.Date, w.Id
                              select new { w.Id, w.WorkoutProgramId, w.Date, program.StartDate, program.EndDate })
            .ToListAsync(ct);
        var result = new List<MissedWorkout>();
        var reserved = new Dictionary<int, HashSet<DateOnly>>();
        foreach (var w in workouts)
        {
            if (!reserved.TryGetValue(w.WorkoutProgramId, out var dates))
            {
                dates = (await db.Workouts.AsNoTracking()
                    .Where(x => x.WorkoutProgramId == w.WorkoutProgramId)
                    .Select(x => x.Date).ToListAsync(ct)).ToHashSet();
                reserved.Add(w.WorkoutProgramId, dates);
            }
            DateOnly? suggestion = null;
            if (asOf <= w.EndDate)
            {
                var firstDay = asOf < w.StartDate ? w.StartDate : asOf;
                for (var day = firstDay; day <= w.EndDate; day = day.AddDays(1))
                {
                    if (!dates.Contains(day)) { suggestion = day; dates.Add(day); break; }
                    if (day == DateOnly.MaxValue) break;
                }
            }
            result.Add(new(w.Id, w.WorkoutProgramId, w.Date, suggestion,
                suggestion.HasValue ? "Свободный день в пределах программы; перенос требует подтверждения." :
                "Свободных будущих дней в этой программе нет. Не переносите выполненные тренировки."));
        }
        return result;
    }

    public async Task<WorkoutEditingService.WorkoutCard> RescheduleMissedAsync(
        string userId, int workoutId, DateOnly newDate, DateOnly asOf, CancellationToken ct)
    {
        var missed = await GetMissedAsync(userId, asOf, ct);
        var workout = missed.FirstOrDefault(x => x.WorkoutId == workoutId)
            ?? throw new WorkoutEditingService.EditError(409, "Занятие не пропущено либо уже имеет результаты.");
        if (newDate < asOf || !workout.SuggestedDate.HasValue)
            throw new WorkoutEditingService.EditError(400, "Выберите будущую свободную дату в программе.");
        return await editing.RescheduleAsync(userId, workoutId,
            new WorkoutEditingService.RescheduleRequest(newDate), ct);
    }
}
