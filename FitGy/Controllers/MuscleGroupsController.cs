
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/muscle-groups")]
public class MuscleGroupsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public MuscleGroupsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetMuscleGroups()
    {
        var muscleGroups = await _context.MuscleGroups
            .AsNoTracking()
            .OrderBy(g => g.Name)
            .ToListAsync();

        return Ok(muscleGroups);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetMuscleGroupById(int id)
    {
        var muscleGroup = await _context.MuscleGroups
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == id);

        if (muscleGroup == null)
        {
            return NotFound("Группа мышц не найдена");
        }

        return Ok(muscleGroup);
    }

    public record CreateMuscleGroupRequest(
        string Name,
        string Description,
        string Location
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateMuscleGroup(
        [FromBody] CreateMuscleGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название группы мышц");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание группы мышц");
        }

        if (string.IsNullOrWhiteSpace(request.Location))
        {
            return BadRequest("Укажите расположение группы мышц");
        }

        var muscleGroup = new MuscleGroup
        {
            Name = request.Name,
            Description = request.Description,
            Location = request.Location
        };

        _context.MuscleGroups.Add(muscleGroup);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetMuscleGroupById),
            new { id = muscleGroup.Id },
            muscleGroup);
    }


    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMuscleGroup(
        int id,
        [FromBody] CreateMuscleGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название группы мышц");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание группы мышц");
        }

        if (string.IsNullOrWhiteSpace(request.Location))
        {
            return BadRequest("Укажите расположение группы мышц");
        }

        var muscleGroup = await _context.MuscleGroups
            .FirstOrDefaultAsync(g => g.Id == id);

        if (muscleGroup == null)
        {
            return NotFound("Группа мышц не найдена");
        }

        muscleGroup.Name = request.Name;
        muscleGroup.Description = request.Description;
        muscleGroup.Location = request.Location;

        await _context.SaveChangesAsync();

        return Ok(muscleGroup);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMuscleGroup(int id)
    {
        var muscleGroup = await _context.MuscleGroups
            .FirstOrDefaultAsync(g => g.Id == id);

        if (muscleGroup == null)
        {
            return NotFound("Группа мышц не найдена");
        }

        bool hasMuscles = await _context.Muscles
            .AnyAsync(m => m.MuscleGroupId == id);

        if (hasMuscles)
        {
            return Conflict("Нельзя удалить группу мышц, содержащую мышцы");
        }

        _context.MuscleGroups.Remove(muscleGroup);

        await _context.SaveChangesAsync();

        return NoContent();
    }




}
