using FitGy.Data;
using FitGy.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/exercise-library")]
public sealed class ExerciseLibraryController : ControllerBase
{
    private readonly FitGyDbContext _db;
    public ExerciseLibraryController(FitGyDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? search,
        [FromQuery] int? muscleId, [FromQuery] int? equipmentId,
        [FromQuery] bool primaryOnly = false, CancellationToken ct = default,
        [FromQuery] int? muscleGroupId = null, [FromQuery] string? difficultyLevel = null)
    {
        var query = _db.Exercises.AsNoTracking().AsSplitQuery();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = ExerciseSelectionService.Normalize(search);
            query = query.Where(x => x.Name.ToLower().Replace("ё", "е").Contains(term));
        }
        if (muscleId.HasValue)
        {
            if (muscleId.Value <= 0) return BadRequest("muscleId должен быть положительным.");
        }
        if (equipmentId.HasValue)
        {
            if (equipmentId.Value <= 0) return BadRequest("equipmentId должен быть положительным.");
            query = query.Where(x => x.ExerciseEquipments.Any(e => e.EquipmentId == equipmentId.Value));
        }
        if (muscleGroupId.HasValue)
        {
            if (muscleGroupId.Value <= 0) return BadRequest("muscleGroupId должен быть положительным.");
        }
        var muscle = muscleId.GetValueOrDefault();
        var group = muscleGroupId.GetValueOrDefault();
        if (muscle != 0 || group != 0 || primaryOnly)
            query = query.Where(x => x.ExerciseMuscles.Any(m =>
                (muscle == 0 || m.MuscleId == muscle) &&
                (group == 0 || m.Muscle.MuscleGroupId == group) &&
                (!primaryOnly || m.IsPrimary)));
        if (!string.IsNullOrWhiteSpace(difficultyLevel))
        {
            var level = difficultyLevel.Trim().ToLowerInvariant();
            query = query.Where(x => x.DifficultyLevel.ToLower() == level);
        }
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new
            {
                x.Id, x.Name, x.Description, x.ExecutionTechnique,
                x.DifficultyLevel, x.Status, x.MovementType, x.LoadType,
                x.IsBodyweight,
                CanonicalName = ExerciseSelectionService.CanonicalName(x.Name),
                Muscles = x.ExerciseMuscles.Select(m => new
                {
                    m.MuscleId, m.Muscle.Name, m.IsPrimary, m.Muscle.MuscleGroupId
                }).ToList(),
                Equipment = x.ExerciseEquipments.Select(e => new
                {
                    e.EquipmentId, e.Equipment.Name
                }).ToList()
            }).ToListAsync(ct);
        return Ok(items);
    }

    [HttpGet("muscles/{muscleId:int}/exercises")]
    public Task<IActionResult> GetByMuscle(int muscleId, CancellationToken ct) =>
        Search(null, muscleId, null, false, ct);
}
