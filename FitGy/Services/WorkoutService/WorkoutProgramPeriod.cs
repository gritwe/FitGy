using FitGy.Data;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Services;

internal static class WorkoutProgramPeriod
{
    public const string ConflictMessage = "Эти даты пересекаются с другой программой. Выберите свободный период.";

    public static Task LockAsync(FitGyDbContext db, string userId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(501, hashtext({userId}))", ct);

    public static Task<bool> IsOccupiedAsync(FitGyDbContext db, string userId, DateOnly startDate,
        DateOnly endDate, CancellationToken ct) =>
        db.WorkoutPrograms.AnyAsync(p => p.UserId == userId && !p.IsArchived &&
            p.StartDate <= endDate && p.EndDate >= startDate, ct);
}
