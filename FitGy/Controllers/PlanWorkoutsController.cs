
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/plan-workouts")]
public class PlanWorkoutsController : ControllerBase
{
    private readonly FitGyDbContext _context;
    private readonly UserManager<User> _userManager;

    public PlanWorkoutsController(
        FitGyDbContext context,
        UserManager<User> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    private string? CurrentUserId =>
        _userManager.GetUserId(User);

    public record SavePlanWorkoutRequest(
        int Sets,
        int Repetitions,
        decimal? Weight,
        int WorkoutId,
        int ExerciseId,
        int Order = 0,
        int RestSeconds = 90,
        bool IsWarmup = false,
        string? Notes = null
    );

    public record PlanWorkoutResponse(
        int Id,
        int Sets,
        int Repetitions,
        decimal? Weight,
        int WorkoutId,
        int ExerciseId,
        int Order,
        int RestSeconds,
        bool IsWarmup,
        string? Notes
    );

    private static PlanWorkoutResponse ToResponse(PlanWorkout p)
    {
        return new PlanWorkoutResponse(
            p.Id,
            p.Sets,
            p.Repetitions,
            p.Weight,
            p.WorkoutId,
            p.ExerciseId,
            p.Order,
            p.RestSeconds,
            p.IsWarmup,
            p.Notes
        );
    }

    private static string? Validate(SavePlanWorkoutRequest r)
    {
        if (r.WorkoutId <= 0)
            return "Некорректный идентификатор тренировки.";

        if (r.ExerciseId <= 0)
            return "Некорректный идентификатор упражнения.";

        if (r.Sets <= 0)
            return "Количество подходов должно быть больше нуля.";

        if (r.Repetitions <= 0)
            return "Количество повторений должно быть больше нуля.";

        if (r.Weight < 0)
            return "Вес не может быть отрицательным.";

        if (r.Order < 0)
            return "Порядок упражнения не может быть отрицательным.";

        if (r.RestSeconds < 0)
            return "Время отдыха не может быть отрицательным.";

        if (r.Notes?.Length > 1000)
            return "Примечание не должно превышать 1000 символов.";

        return null;
    }

    private IQueryable<PlanWorkout> OwnedPlans(string userId)
    {
        return _context.PlanWorkouts.Where(p =>
            p.Workout.WorkoutProgram.UserId == userId);
    }

    // Блокировка тренировки принадлежит общей схеме
    // синхронизации с WorkoutSessionsController.
    private async Task<bool> LockWorkoutAsync(
        int workoutId,
        string userId)
    {
        var workouts = await _context.Workouts
            .FromSqlInterpolated($"""
                SELECT w.*
                FROM "Workouts" AS w
                INNER JOIN "WorkoutPrograms" AS p
                    ON p."Id" = w."WorkoutProgramId"
                WHERE w."Id" = {workoutId}
                  AND p."UserId" = {userId}
                FOR UPDATE OF w
                """)
            .AsNoTracking()
            .ToListAsync();

        return workouts.Count > 0;
    }

    private async Task<bool> HasCompletedSessionAsync(
        int workoutId)
    {
        return await _context.WorkoutSessions.AnyAsync(s =>
            s.WorkoutId == workoutId &&
            s.Status == "Completed");
    }

    private async Task<bool> HasRecordedResultAsync(
        int workoutId,
        int exerciseId)
    {
        return await _context.WorkoutResults.AnyAsync(r =>
            r.WorkoutId == workoutId &&
            r.ExerciseId == exerciseId);
    }

    // GET /api/plan-workouts
    [HttpGet]
    public async Task<IActionResult> GetPlanWorkouts()
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var plans = await OwnedPlans(userId)
            .AsNoTracking()
            .OrderBy(p => p.WorkoutId)
            .ThenBy(p => p.Order)
            .ThenBy(p => p.Id)
            .ToListAsync();

        return Ok(plans.Select(ToResponse));
    }

    // GET /api/plan-workouts/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetPlanWorkoutById(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var plan = await OwnedPlans(userId)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id);

        if (plan == null)
            return NotFound("Упражнение плана не найдено.");

        return Ok(ToResponse(plan));
    }

    // POST /api/plan-workouts
    [HttpPost]
    public async Task<IActionResult> CreatePlanWorkout(
        [FromBody] SavePlanWorkoutRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var error = Validate(request);

        if (error != null)
            return BadRequest(error);

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        if (!await LockWorkoutAsync(request.WorkoutId, userId))
            return NotFound("Тренировка не найдена.");

        if (await HasCompletedSessionAsync(request.WorkoutId))
        {
            return Conflict(
                "Нельзя добавлять упражнения в завершённую тренировку.");
        }

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
            return BadRequest("Упражнение не найдено.");

        var plan = new PlanWorkout
        {
            Sets = request.Sets,
            Repetitions = request.Repetitions,
            Weight = request.Weight,
            WorkoutId = request.WorkoutId,
            ExerciseId = request.ExerciseId,
            Order = request.Order,
            RestSeconds = request.RestSeconds,
            IsWarmup = request.IsWarmup,
            Notes = request.Notes
        };

        _context.PlanWorkouts.Add(plan);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return CreatedAtAction(
            nameof(GetPlanWorkoutById),
            new { id = plan.Id },
            ToResponse(plan));
    }

    // PUT /api/plan-workouts/{id}
    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdatePlanWorkout(
        int id,
        [FromBody] SavePlanWorkoutRequest request)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        var error = Validate(request);

        if (error != null)
            return BadRequest(error);

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        // Первоначально определяем исходную тренировку.
        var original = await OwnedPlans(userId)
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.WorkoutId
            })
            .FirstOrDefaultAsync();

        if (original == null)
            return NotFound("Упражнение плана не найдено.");

        // При переносе блокируем обе тренировки
        // в одинаковом порядке, чтобы снизить риск deadlock.
        var workoutIds = new[]
        {
            original.WorkoutId,
            request.WorkoutId
        }
        .Distinct()
        .OrderBy(x => x)
        .ToArray();

        foreach (var workoutId in workoutIds)
        {
            if (!await LockWorkoutAsync(workoutId, userId))
                return NotFound("Тренировка не найдена.");
        }

        var plan = await OwnedPlans(userId)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (plan == null)
            return NotFound("Упражнение плана не найдено.");

        // Запись могла измениться до получения блокировки.
        // Не разрешаем использовать устаревший исходный WorkoutId.
        if (plan.WorkoutId != original.WorkoutId)
        {
            return Conflict(
                "План упражнения был изменён другим запросом. Повторите операцию.");
        }

        foreach (var workoutId in workoutIds)
        {
            if (await HasCompletedSessionAsync(workoutId))
            {
                return Conflict(
                    "Нельзя изменять план завершённой тренировки.");
            }
        }

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
            return BadRequest("Упражнение не найдено.");

        var exerciseChanged =
            plan.ExerciseId != request.ExerciseId;

        var workoutChanged =
            plan.WorkoutId != request.WorkoutId;

        if (exerciseChanged || workoutChanged)
        {
            if (await HasRecordedResultAsync(
                plan.WorkoutId,
                plan.ExerciseId))
            {
                return Conflict(
                    "Нельзя заменить или перенести упражнение, " +
                    "по которому уже сохранены результаты.");
            }
        }

        plan.Sets = request.Sets;
        plan.Repetitions = request.Repetitions;
        plan.Weight = request.Weight;
        plan.WorkoutId = request.WorkoutId;
        plan.ExerciseId = request.ExerciseId;
        plan.Order = request.Order;
        plan.RestSeconds = request.RestSeconds;
        plan.IsWarmup = request.IsWarmup;
        plan.Notes = request.Notes;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(ToResponse(plan));
    }

    // DELETE /api/plan-workouts/{id}
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeletePlanWorkout(int id)
    {
        var userId = CurrentUserId;

        if (userId == null)
            return Unauthorized();

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var original = await OwnedPlans(userId)
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new
            {
                p.WorkoutId
            })
            .FirstOrDefaultAsync();

        if (original == null)
            return NotFound("Упражнение плана не найдено.");

        if (!await LockWorkoutAsync(original.WorkoutId, userId))
            return NotFound("Тренировка не найдена.");

        var plan = await OwnedPlans(userId)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (plan == null)
            return NotFound("Упражнение плана не найдено.");

        if (plan.WorkoutId != original.WorkoutId)
        {
            return Conflict(
                "План упражнения был изменён другим запросом. Повторите операцию.");
        }

        if (await HasCompletedSessionAsync(plan.WorkoutId))
        {
            return Conflict(
                "Нельзя удалять упражнения завершённой тренировки.");
        }

        if (await HasRecordedResultAsync(
            plan.WorkoutId,
            plan.ExerciseId))
        {
            return Conflict(
                "Нельзя удалить упражнение с сохранёнными результатами.");
        }

        _context.PlanWorkouts.Remove(plan);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }
}
