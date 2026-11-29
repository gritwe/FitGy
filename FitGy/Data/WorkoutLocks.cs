using FitGy.Models;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Data;

internal static class WorkoutLocks
{
    public static async Task<Workout?> LockWorkoutAsync(this FitGyDbContext db, int workoutId, string userId,
        CancellationToken ct = default, bool tracked = false)
    {
        var query = db.Workouts.FromSqlInterpolated($"""
            SELECT w.* FROM "Workouts" AS w
            JOIN "WorkoutPrograms" AS p ON p."Id" = w."WorkoutProgramId"
            WHERE w."Id" = {workoutId} AND p."UserId" = {userId}
            FOR UPDATE OF w
            """);
        var rows = await (tracked ? query : query.AsNoTracking()).ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public static async Task<WorkoutSession?> LockSessionAsync(this FitGyDbContext db, int sessionId, string userId,
        CancellationToken ct = default)
    {
        var workoutIds = db.WorkoutsForUser(userId).Select(workout => workout.Id);
        var workoutId = await db.WorkoutSessions.AsNoTracking()
            .Where(s => s.Id == sessionId && workoutIds.Contains(s.WorkoutId))
            .Select(s => (int?)s.WorkoutId).SingleOrDefaultAsync(ct);
        if (workoutId is not int id || await db.LockWorkoutAsync(id, userId, ct) == null) return null;

        var rows = await db.WorkoutSessions.FromSqlInterpolated($"""
            SELECT * FROM "WorkoutSessions" WHERE "Id" = {sessionId} AND "WorkoutId" = {id}
            FOR UPDATE
            """).ToListAsync(ct);
        return rows.SingleOrDefault();
    }
}
