using FitGy.Data;
using FitGy.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FitGy.Services;

/// <summary>Быстрая отметка без вымышленных результатов или подходов.</summary>
public sealed class WorkoutCompletionService(FitGyDbContext db)
{
    public sealed record CompletionResponse(
        int SessionId, int WorkoutId, string Status, string? CompletionMode,
        DateTime StartedAtUtc, DateTime? CompletedAtUtc);

    public sealed class CompletionException(int statusCode, string message) : Exception(message)
    {
        public int StatusCode { get; } = statusCode;
    }

    // Все операции, создающие/удаляющие сессию, сначала блокируют Workout.
    // Это тот же порядок блокировки, что в WorkoutSessionsController.
    private async Task<bool> LockOwnedWorkout(int workoutId, string userId, CancellationToken ct)
    {
        var rows = await db.Workouts.FromSqlInterpolated($"""
            SELECT w.* FROM "Workouts" AS w
            INNER JOIN "WorkoutPrograms" AS p ON p."Id" = w."WorkoutProgramId"
            WHERE w."Id" = {workoutId} AND p."UserId" = {userId}
            FOR UPDATE OF w
            """).AsNoTracking().ToListAsync(ct);
        return rows.Count != 0;
    }

    private static CompletionResponse Response(WorkoutSession s) =>
        new(s.Id, s.WorkoutId, s.Status, s.CompletionMode, s.StartedAtUtc, s.CompletedAtUtc);

    public async Task<CompletionResponse> MarkQuickAsync(string userId, int workoutId, CancellationToken ct)
    {
        if (workoutId <= 0) throw new CompletionException(400, "Некорректный ID тренировки.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockOwnedWorkout(workoutId, userId, ct))
            throw new CompletionException(404, "Тренировка не найдена.");

        var existing = await db.WorkoutSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.WorkoutId == workoutId, ct);
        if (existing != null)
            throw new CompletionException(409,
                existing.CompletionMode == "Quick" && existing.Status == "Completed"
                    ? "Тренировка уже отмечена выполненной."
                    : "У тренировки уже есть сессия. Быстрая отметка недоступна.");

        // Старые агрегированные результаты могут существовать без сессии.
        if (await db.WorkoutResults.AnyAsync(r => r.WorkoutId == workoutId, ct))
            throw new CompletionException(409, "У тренировки уже есть результаты выполнения.");

        var now = DateTime.UtcNow;
        var session = new WorkoutSession
        {
            WorkoutId = workoutId,
            StartedAtUtc = now,
            CompletedAtUtc = now,
            Status = "Completed",
            CompletionMode = "Quick"
        };
        db.WorkoutSessions.Add(session);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg &&
                                           pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            throw new CompletionException(409, "Тренировка уже отмечена или запущена.");
        }
        return Response(session);
    }

    public async Task<object> UndoQuickAsync(string userId, int workoutId, CancellationToken ct)
    {
        if (workoutId <= 0) throw new CompletionException(400, "Некорректный ID тренировки.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (!await LockOwnedWorkout(workoutId, userId, ct))
            throw new CompletionException(404, "Тренировка не найдена.");

        // Удерживаем блокировку самой сессии до удаления.
        var sessions = await db.WorkoutSessions.FromSqlInterpolated($"""
            SELECT s.* FROM "WorkoutSessions" AS s
            WHERE s."WorkoutId" = {workoutId}
            FOR UPDATE OF s
            """).ToListAsync(ct);
        var session = sessions.FirstOrDefault();
        if (session == null)
            throw new CompletionException(409, "У тренировки нет быстрой отметки.");
        if (session.Status != "Completed" || session.CompletionMode != "Quick")
            throw new CompletionException(409, "Можно отменять только быструю отметку.");

        if (await db.WorkoutResults.AnyAsync(r => r.WorkoutId == workoutId ||
                                                   r.WorkoutSessionId == session.Id, ct))
            throw new CompletionException(409, "Невозможно отменить отметку: есть результаты выполнения.");

        db.WorkoutSessions.Remove(session);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new { WorkoutId = workoutId, Status = "NotStarted", CompletionMode = (string?)null };
    }
}
