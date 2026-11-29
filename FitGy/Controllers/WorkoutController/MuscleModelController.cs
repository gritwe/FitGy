using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/muscle-model")]
public sealed class MuscleModelController : ControllerBase
{
    private readonly FitGyDbContext _db;
    private readonly IWebHostEnvironment _environment;

    public MuscleModelController(FitGyDbContext db, IWebHostEnvironment environment)
    {
        _db = db;
        _environment = environment;
    }

    public sealed record SaveMappingRequest(int? MuscleId);

    private Task<List<MuscleModelCatalog.Part>> LoadCatalogAsync(CancellationToken ct)
    {
        var root = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        return MuscleModelCatalog.LoadAsync(root, ct);
    }

    [HttpGet("catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken ct)
    {
        var parts = await LoadCatalogAsync(ct);
        var mapping = await _db.MuscleModelMappings.AsNoTracking()
            .ToDictionaryAsync(x => x.ObjectName, x => x.MuscleId, ct);
        return Ok(parts.Select(p => new
        {
            p.ObjectName, p.NameRu, p.NameLatin, p.Description, p.Group,
            MuscleId = mapping.TryGetValue(p.ObjectName, out var id) ? (int?)id : null
        }));
    }

    [HttpGet("objects/{objectName}")]
    public async Task<IActionResult> GetObject(string objectName, CancellationToken ct)
    {
        var part = (await LoadCatalogAsync(ct))
            .FirstOrDefault(x => x.ObjectName == objectName);
        if (part is null) return NotFound("Объект отсутствует в модели.");

        var muscle = await (from mapping in _db.MuscleModelMappings.AsNoTracking()
                            join row in _db.Muscles on mapping.MuscleId equals row.Id
                            join muscleGroup in _db.MuscleGroups on row.MuscleGroupId equals muscleGroup.Id
                            where mapping.ObjectName == objectName
                            select new { row.Id, row.Name, row.Description, row.Location, row.MuscleGroupId,
                                MuscleGroupName = muscleGroup.Name }).SingleOrDefaultAsync(ct);
        if (muscle is null)
            return Ok(new { Part = part, Muscle = (object?)null, Exercises = Array.Empty<object>() });

        var exercises = await (from link in _db.ExerciseMuscles.AsNoTracking()
                               join exercise in _db.Exercises on link.ExerciseId equals exercise.Id
                               where link.MuscleId == muscle.Id
                               orderby link.IsPrimary descending, exercise.Name, exercise.Id
                               select new
                               {
                                   link.ExerciseId, exercise.Name, exercise.DifficultyLevel,
                                   exercise.Status, link.IsPrimary
                               }).ToListAsync(ct);
        return Ok(new { Part = part, Muscle = (object)muscle, Exercises = (object)exercises });
    }

    [HttpPut("mappings/{objectName}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SaveMapping(string objectName,
        [FromBody] SaveMappingRequest request, CancellationToken ct)
    {
        if (!(await LoadCatalogAsync(ct)).Any(x => x.ObjectName == objectName))
            return NotFound("Объект отсутствует в модели.");
        if (request.MuscleId is <= 0)
            return BadRequest("Идентификатор мышцы должен быть положительным.");
        if (request.MuscleId is int muscleId &&
            !await _db.Muscles.AnyAsync(x => x.Id == muscleId, ct))
            return BadRequest("Указанной мышцы нет в справочнике.");

        var existing = await _db.MuscleModelMappings
            .FirstOrDefaultAsync(x => x.ObjectName == objectName, ct);
        if (request.MuscleId is null)
        {
            if (existing is not null) _db.MuscleModelMappings.Remove(existing);
        }
        else if (existing is null)
        {
            _db.MuscleModelMappings.Add(new MuscleModelMapping
            {
                ObjectName = objectName, MuscleId = request.MuscleId.Value
            });
        }
        else
        {
            existing.MuscleId = request.MuscleId.Value;
        }
        await _db.SaveChangesAsync(ct);
        return Ok(new { ObjectName = objectName, request.MuscleId });
    }
}
