using FitGy.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/exercise-library")]
public sealed class ExerciseLibraryController(FitGyDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? search,
        [FromQuery] int? muscleId, [FromQuery] int? equipmentId,
        [FromQuery] bool primaryOnly = false, CancellationToken ct = default,
        [FromQuery] int? muscleGroupId = null, [FromQuery] string? difficultyLevel = null)
    {
        var query = db.Exercises.AsNoTracking().AsSplitQuery();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant().Replace('ё', 'е');
            query = query.Where(x => x.Name.ToLower().Replace("ё", "е").Contains(term));
        }
        if (muscleId <= 0 || equipmentId <= 0 || muscleGroupId <= 0)
            return BadRequest("Идентификаторы фильтров должны быть положительными.");

        if (equipmentId.HasValue)
            query = query.Where(exercise => db.ExerciseEquipments.Any(link =>
                link.ExerciseId == exercise.Id && link.EquipmentId == equipmentId));

        if (muscleId.HasValue || muscleGroupId.HasValue || primaryOnly)
        {
            var muscles = db.ExerciseMuscles.AsQueryable();
            if (muscleId.HasValue)
                muscles = muscles.Where(link => link.MuscleId == muscleId);
            if (muscleGroupId.HasValue)
                muscles = muscles.Where(link => db.Muscles.Any(muscle =>
                    muscle.Id == link.MuscleId && muscle.MuscleGroupId == muscleGroupId));
            if (primaryOnly)
                muscles = muscles.Where(link => link.IsPrimary);

            query = query.Where(exercise => muscles.Any(link => link.ExerciseId == exercise.Id));
        }

        if (!string.IsNullOrWhiteSpace(difficultyLevel))
        {
            var level = difficultyLevel.Trim().ToLowerInvariant();
            query = query.Where(x => x.DifficultyLevel.ToLower() == level);
        }
        var items = await query.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new
            {
                x.Id, x.Name, x.Description, x.ExecutionTechnique,
                x.DifficultyLevel, x.Status,
                x.IsBodyweight,
                Muscles = (from link in db.ExerciseMuscles
                           join row in db.Muscles on link.MuscleId equals row.Id
                           where link.ExerciseId == x.Id
                           select new { link.MuscleId, row.Name, link.IsPrimary, row.MuscleGroupId }).ToList(),
                Equipment = (from link in db.ExerciseEquipments
                             join row in db.Equipment on link.EquipmentId equals row.Id
                             where link.ExerciseId == x.Id
                             select new { link.EquipmentId, row.Name }).ToList()
            }).ToListAsync(ct);
        return Ok(items);
    }

}
