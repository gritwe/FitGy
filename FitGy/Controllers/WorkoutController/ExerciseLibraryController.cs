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
            query = query.Where(x => _db.ExerciseEquipments.Any(e => e.ExerciseId == x.Id && e.EquipmentId == equipmentId.Value));
        }
        if (muscleGroupId.HasValue)
        {
            if (muscleGroupId.Value <= 0) return BadRequest("muscleGroupId должен быть положительным.");
        }
        var muscle = muscleId.GetValueOrDefault();
        var group = muscleGroupId.GetValueOrDefault();
        if (muscle != 0 || group != 0 || primaryOnly)
            query = query.Where(x => _db.ExerciseMuscles.Any(m => m.ExerciseId == x.Id &&
                (muscle == 0 || m.MuscleId == muscle) &&
                (group == 0 || _db.Muscles.Any(row => row.Id == m.MuscleId && row.MuscleGroupId == group)) &&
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
                Muscles = (from link in _db.ExerciseMuscles
                           join row in _db.Muscles on link.MuscleId equals row.Id
                           where link.ExerciseId == x.Id
                           select new { link.MuscleId, row.Name, link.IsPrimary, row.MuscleGroupId }).ToList(),
                Equipment = (from link in _db.ExerciseEquipments
                             join row in _db.Equipments on link.EquipmentId equals row.Id
                             where link.ExerciseId == x.Id
                             select new { link.EquipmentId, row.Name }).ToList()
            }).ToListAsync(ct);
        return Ok(items);
    }

    [HttpGet("muscles/{muscleId:int}/exercises")]
    public Task<IActionResult> GetByMuscle(int muscleId, CancellationToken ct) =>
        Search(null, muscleId, null, false, ct);
}
