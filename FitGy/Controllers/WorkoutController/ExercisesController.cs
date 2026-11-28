using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/exercises")]
public class ExercisesController : ControllerBase
{
    private readonly FitGyDbContext _context;
    public ExercisesController(FitGyDbContext context) => _context = context;

    public record CreateExerciseRequest(
        string Name,
        string Description,
        string ExecutionTechnique,
        string DifficultyLevel,
        string Status,
        string? MovementType = null,
        string? LoadType = null,
        bool IsBodyweight = false,
        List<int>? PrimaryMuscleIds = null,
        List<int>? SecondaryMuscleIds = null,
        List<int>? EquipmentIds = null);

    private static object ToResponse(Exercise e) => new
    {
        e.Id, e.Name, e.Description, e.ExecutionTechnique,
        e.DifficultyLevel, e.Status, e.MovementType, e.LoadType, e.IsBodyweight,
        PrimaryMuscleIds = e.ExerciseMuscles.Where(m => m.IsPrimary).Select(m => m.MuscleId).OrderBy(x => x).ToArray(),
        SecondaryMuscleIds = e.ExerciseMuscles.Where(m => !m.IsPrimary).Select(m => m.MuscleId).OrderBy(x => x).ToArray(),
        EquipmentIds = e.ExerciseEquipments.Select(x => x.EquipmentId).OrderBy(x => x).ToArray()
    };

    private IQueryable<Exercise> WithReferences() => _context.Exercises
        .Include(e => e.ExerciseMuscles)
        .Include(e => e.ExerciseEquipments)
        .AsSplitQuery();

    [HttpGet]
    public async Task<IActionResult> GetExercises(
        [FromQuery] string? search = null,
        [FromQuery] int? muscleId = null,
        [FromQuery] int? muscleGroupId = null,
        [FromQuery] int? equipmentId = null,
        [FromQuery] string? difficultyLevel = null,
        [FromQuery] string? status = null,
        [FromQuery] bool? isBodyweight = null,
        [FromQuery] bool primaryOnly = false)
    {
        var query = WithReferences().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => EF.Functions.ILike(e.Name, $"%{term}%"));
        }
        if (muscleId is > 0)
            query = query.Where(e => e.ExerciseMuscles.Any(m => m.MuscleId == muscleId && (!primaryOnly || m.IsPrimary)));
        if (muscleGroupId is > 0)
            query = query.Where(e => e.ExerciseMuscles.Any(m => m.Muscle.MuscleGroupId == muscleGroupId && (!primaryOnly || m.IsPrimary)));
        if (equipmentId is > 0)
            query = query.Where(e => e.ExerciseEquipments.Any(x => x.EquipmentId == equipmentId));
        if (!string.IsNullOrWhiteSpace(difficultyLevel))
            query = query.Where(e => e.DifficultyLevel == difficultyLevel.Trim());
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(e => e.Status == status.Trim());
        if (isBodyweight.HasValue)
            query = query.Where(e => e.IsBodyweight == isBodyweight.Value);
        var exercises = await query.OrderBy(e => e.Name).ThenBy(e => e.Id).ToListAsync();
        return Ok(exercises.Select(ToResponse).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetExerciseById(int id)
    {
        var exercise = await WithReferences().AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
        return exercise is null ? NotFound("Упражнение не найдено") : Ok(ToResponse(exercise));
    }

    private async Task<string?> ValidateAsync(CreateExerciseRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200 ||
            string.IsNullOrWhiteSpace(request.Description) ||
            string.IsNullOrWhiteSpace(request.ExecutionTechnique) ||
            string.IsNullOrWhiteSpace(request.DifficultyLevel) || request.DifficultyLevel.Trim().Length > 60 ||
            string.IsNullOrWhiteSpace(request.Status) || request.Status.Trim().Length > 60 ||
            (request.MovementType?.Length ?? 0) > 60 || (request.LoadType?.Length ?? 0) > 60)
            return "Проверьте обязательные поля и длину значений упражнения.";

        var primary = request.PrimaryMuscleIds ?? new();
        var secondary = request.SecondaryMuscleIds ?? new();
        var equipment = request.EquipmentIds ?? new();
        if (primary.Concat(secondary).Concat(equipment).Any(x => x <= 0))
            return "Идентификаторы мышц и оборудования должны быть положительными.";
        if (primary.Count != primary.Distinct().Count() ||
            secondary.Count != secondary.Distinct().Count() ||
            equipment.Count != equipment.Distinct().Count() ||
            primary.Intersect(secondary).Any())
            return "Обнаружены повторяющиеся идентификаторы или мышца указана одновременно как основная и дополнительная.";
        var muscleIds = primary.Concat(secondary).ToArray();
        if (muscleIds.Length != await _context.Muscles.CountAsync(m => muscleIds.Contains(m.Id)))
            return "Одна или несколько мышц не найдены.";
        if (equipment.Count != await _context.Equipments.CountAsync(e => equipment.Contains(e.Id)))
            return "Одна или несколько единиц оборудования не найдены.";
        var status = NormalizeStatus(request.Status);
        if (status is not ("active" or "inactive"))
            return "Укажите статус active или inactive.";
        if (status == "active" && primary.Count == 0)
            return "Для активного упражнения укажите основную мышцу.";
        if (status == "active" && !request.IsBodyweight && equipment.Count == 0)
            return "Укажите инвентарь для упражнения с внешней нагрузкой.";
        return null;
    }

    private static string NormalizeStatus(string value) => value.Trim().ToLowerInvariant() switch
    {
        "активно" => "active",
        "неактивно" => "inactive",
        var status => status
    };

    private static void ApplyFields(Exercise e, CreateExerciseRequest r)
    {
        e.Name = r.Name.Trim();
        e.Description = r.Description.Trim();
        e.ExecutionTechnique = r.ExecutionTechnique.Trim();
        e.DifficultyLevel = r.DifficultyLevel.Trim();
        e.Status = NormalizeStatus(r.Status);
        e.MovementType = r.MovementType?.Trim() ?? string.Empty;
        e.LoadType = r.LoadType?.Trim() ?? string.Empty;
        e.IsBodyweight = r.IsBodyweight;
    }

    private static void ApplyReferences(Exercise e, CreateExerciseRequest r)
    {
        e.ExerciseMuscles.Clear();
        foreach (var id in r.PrimaryMuscleIds ?? new())
            e.ExerciseMuscles.Add(new ExerciseMuscle { MuscleId = id, IsPrimary = true });
        foreach (var id in r.SecondaryMuscleIds ?? new())
            e.ExerciseMuscles.Add(new ExerciseMuscle { MuscleId = id, IsPrimary = false });
        e.ExerciseEquipments.Clear();
        foreach (var id in r.EquipmentIds ?? new())
            e.ExerciseEquipments.Add(new ExerciseEquipment { EquipmentId = id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateExercise([FromBody] CreateExerciseRequest request)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return BadRequest(error);
        var exercise = new Exercise();
        ApplyFields(exercise, request);
        ApplyReferences(exercise, request);
        _context.Exercises.Add(exercise);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetExerciseById), new { id = exercise.Id }, ToResponse(exercise));
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateExercise(int id, [FromBody] CreateExerciseRequest request)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return BadRequest(error);
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var exercise = await WithReferences().FirstOrDefaultAsync(e => e.Id == id);
        if (exercise is null) return NotFound("Упражнение не найдено");
        ApplyFields(exercise, request);
        _context.ExerciseMuscles.RemoveRange(exercise.ExerciseMuscles);
        _context.ExerciseEquipments.RemoveRange(exercise.ExerciseEquipments);
        await _context.SaveChangesAsync();
        exercise.ExerciseMuscles.Clear();
        exercise.ExerciseEquipments.Clear();
        ApplyReferences(exercise, request);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(ToResponse(exercise));
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteExercise(int id)
    {
        var exercise = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == id);
        if (exercise is null) return NotFound("Упражнение не найдено");
        if (await _context.PlanWorkouts.AnyAsync(p => p.ExerciseId == id) ||
            await _context.WorkoutResults.AnyAsync(r => r.ExerciseId == id))
            return Conflict("Нельзя удалить упражнение, которое используется в тренировках");
        _context.Exercises.Remove(exercise);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
