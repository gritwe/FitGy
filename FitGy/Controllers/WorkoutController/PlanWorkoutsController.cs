using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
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
        string? Notes,
        int? RepetitionsMax = null,
        int? RepsInReserve = null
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
            p.Notes,
            p.RepetitionsMax,
            p.RepsInReserve
        );
    }

    private static string? Validate(SavePlanWorkoutRequest r)
    {
        if (r.WorkoutId <= 0)
            return "Некорректный идентификатор тренировки.";

        if (r.ExerciseId <= 0)
            return "Некорректный идентификатор упражнения.";

        if (r.Sets is < 1 or > 20)
            return "Количество подходов должно быть от 1 до 20.";

        if (r.Repetitions is < 0 or > 1000)
            return "Количество повторений должно быть от 0 до 1000.";

        if (r.Weight is < 0 or > 999999.99m)
            return "Укажите вес от 0 до 999999,99 кг.";

        if (r.Order < 0)
            return "Порядок упражнения не может быть отрицательным.";

        if (r.RestSeconds is < 0 or > 3600)
            return "Время отдыха должно быть от 0 до 3600 секунд.";

        if (r.Notes?.Length > 1000)
            return "Примечание не должно превышать 1000 символов.";

        return null;
    }

    private IQueryable<PlanWorkout> OwnedPlans(string userId)
    {
        return _context.PlanWorkouts.Where(p =>
            _context.Workouts.Any(workout => workout.Id == p.WorkoutId &&
                _context.WorkoutPrograms.Any(program => program.Id == workout.WorkoutProgramId && program.UserId == userId)));
    }

    private async Task<int?> AvailableOrder(SavePlanWorkoutRequest request, PlanWorkout? current = null)
    {
        var plans = _context.PlanWorkouts.Where(p => p.WorkoutId == request.WorkoutId && p.Id != (current == null ? 0 : current.Id));
        var order = request.Order;
        if (order == 0)
        {
            if (current?.WorkoutId == request.WorkoutId) order = current.Order;
            else
            {
                var last = await plans.MaxAsync(p => (int?)p.Order) ?? 0;
                if (last == int.MaxValue) return null;
                order = last + 1;
            }
        }
        return await plans.AnyAsync(p => p.ExerciseId == request.ExerciseId || p.Order == order) ? null : order;
    }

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

        if (await _context.LockWorkoutAsync(request.WorkoutId, userId) == null)
            return NotFound("Тренировка не найдена.");

        if (await WorkoutEditingService.HasStartedAsync(_context, request.WorkoutId))
        {
            return Conflict(
                "Нельзя добавлять упражнения после начала тренировки.");
        }

        var exerciseExists = await _context.Exercises
            .AnyAsync(e => e.Id == request.ExerciseId);

        if (!exerciseExists)
            return BadRequest("Упражнение не найдено.");

        var order = await AvailableOrder(request);
        if (order is null) return Conflict("Упражнение или его позиция уже есть в тренировке.");
        var plan = new PlanWorkout
        {
            Sets = request.Sets,
            Repetitions = request.Repetitions,
            Weight = request.Weight,
            WorkoutId = request.WorkoutId,
            ExerciseId = request.ExerciseId,
            Order = order.Value,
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
            if (await _context.LockWorkoutAsync(workoutId, userId) == null)
                return NotFound("Тренировка не найдена.");
        }

        var plan = await OwnedPlans(userId)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (plan == null)
            return NotFound("Упражнение плана не найдено.");

        if (plan.WorkoutId != original.WorkoutId)
        {
            return Conflict(
                "План упражнения был изменён другим запросом. Повторите операцию.");
        }

        foreach (var workoutId in workoutIds)
        {
            if (await WorkoutEditingService.HasStartedAsync(_context, workoutId))
            {
                return Conflict(
                    "Нельзя изменять план после начала тренировки.");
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

        var order = await AvailableOrder(request, plan);
        if (order is null) return Conflict("Упражнение или его позиция уже есть в тренировке.");

        if (exerciseChanged || workoutChanged || plan.Repetitions != request.Repetitions)
        {
            plan.RepetitionsMax = null;
            plan.RepsInReserve = null;
        }
        plan.Sets = request.Sets;
        plan.Repetitions = request.Repetitions;
        plan.Weight = request.Weight;
        plan.WorkoutId = request.WorkoutId;
        plan.ExerciseId = request.ExerciseId;
        plan.Order = order.Value;
        plan.RestSeconds = request.RestSeconds;
        plan.IsWarmup = request.IsWarmup;
        plan.Notes = request.Notes;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(ToResponse(plan));
    }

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

        if (await _context.LockWorkoutAsync(original.WorkoutId, userId) == null)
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

        if (await WorkoutEditingService.HasStartedAsync(_context, plan.WorkoutId))
        {
            return Conflict(
                "Нельзя удалять упражнения после начала тренировки.");
        }

        _context.PlanWorkouts.Remove(plan);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return NoContent();
    }
}
