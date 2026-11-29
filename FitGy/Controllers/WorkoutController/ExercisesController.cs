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

    private IQueryable<object> Responses(IQueryable<Exercise> query) => query.AsSplitQuery().Select(e => new
    {
        e.Id, e.Name, e.Description, e.ExecutionTechnique,
        e.DifficultyLevel, e.Status, e.MovementType, e.LoadType, e.IsBodyweight,
        PrimaryMuscleIds = _context.ExerciseMuscles.Where(m => m.ExerciseId == e.Id && m.IsPrimary).Select(m => m.MuscleId).OrderBy(x => x).ToArray(),
        SecondaryMuscleIds = _context.ExerciseMuscles.Where(m => m.ExerciseId == e.Id && !m.IsPrimary).Select(m => m.MuscleId).OrderBy(x => x).ToArray(),
        EquipmentIds = _context.ExerciseEquipments.Where(link => link.ExerciseId == e.Id).Select(x => x.EquipmentId).OrderBy(x => x).ToArray()
    });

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
        var query = _context.Exercises.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => EF.Functions.ILike(e.Name, $"%{term}%"));
        }
        if (muscleId is > 0)
            query = query.Where(e => _context.ExerciseMuscles.Any(m => m.ExerciseId == e.Id && m.MuscleId == muscleId && (!primaryOnly || m.IsPrimary)));
        if (muscleGroupId is > 0)
            query = query.Where(e => _context.ExerciseMuscles.Any(m => m.ExerciseId == e.Id &&
                _context.Muscles.Any(muscle => muscle.Id == m.MuscleId && muscle.MuscleGroupId == muscleGroupId) && (!primaryOnly || m.IsPrimary)));
        if (equipmentId is > 0)
            query = query.Where(e => _context.ExerciseEquipments.Any(link => link.ExerciseId == e.Id && link.EquipmentId == equipmentId));
        if (!string.IsNullOrWhiteSpace(difficultyLevel))
            query = query.Where(e => e.DifficultyLevel == difficultyLevel.Trim());
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(e => e.Status == status.Trim());
        if (isBodyweight.HasValue)
            query = query.Where(e => e.IsBodyweight == isBodyweight.Value);
        var exercises = await Responses(query.OrderBy(e => e.Name).ThenBy(e => e.Id)).ToListAsync();
        return Ok(exercises);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetExerciseById(int id)
    {
        var exercise = await Responses(_context.Exercises.AsNoTracking().Where(e => e.Id == id)).FirstOrDefaultAsync();
        return exercise is null ? NotFound("Упражнение не найдено") : Ok(exercise);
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

    private void AddReferences(int exerciseId, CreateExerciseRequest request)
    {
        foreach (var id in request.PrimaryMuscleIds ?? [])
            _context.ExerciseMuscles.Add(new ExerciseMuscle { ExerciseId = exerciseId, MuscleId = id, IsPrimary = true });
        foreach (var id in request.SecondaryMuscleIds ?? [])
            _context.ExerciseMuscles.Add(new ExerciseMuscle { ExerciseId = exerciseId, MuscleId = id, IsPrimary = false });
        foreach (var id in request.EquipmentIds ?? [])
            _context.ExerciseEquipments.Add(new ExerciseEquipment { ExerciseId = exerciseId, EquipmentId = id });
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateExercise([FromBody] CreateExerciseRequest request)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return BadRequest(error);
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var exercise = new Exercise();
        ApplyFields(exercise, request);
        _context.Exercises.Add(exercise);
        await _context.SaveChangesAsync();
        AddReferences(exercise.Id, request);
        await _context.SaveChangesAsync();
        var response = await Responses(_context.Exercises.AsNoTracking().Where(e => e.Id == exercise.Id)).SingleAsync();
        await transaction.CommitAsync();
        return CreatedAtAction(nameof(GetExerciseById), new { id = exercise.Id }, response);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateExercise(int id, [FromBody] CreateExerciseRequest request)
    {
        var error = await ValidateAsync(request);
        if (error is not null) return BadRequest(error);
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var exercise = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == id);
        if (exercise is null) return NotFound("Упражнение не найдено");
        ApplyFields(exercise, request);
        await _context.ExerciseMuscles.Where(link => link.ExerciseId == id).ExecuteDeleteAsync();
        await _context.ExerciseEquipments.Where(link => link.ExerciseId == id).ExecuteDeleteAsync();
        AddReferences(id, request);
        await _context.SaveChangesAsync();
        var response = await Responses(_context.Exercises.AsNoTracking().Where(e => e.Id == id)).SingleAsync();
        await transaction.CommitAsync();
        return Ok(response);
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
