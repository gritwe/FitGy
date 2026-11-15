
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/muscles")]
public class MusclesController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public MusclesController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetMuscles()
    {
        var muscles = await _context.Muscles
            .AsNoTracking()
            .OrderBy(m => m.MuscleGroupId)
            .ThenBy(m => m.Name)
            .Select(m => new
            {
                m.Id,
                m.Name,
                m.Description,
                m.Location,
                m.MuscleGroupId
            })
            .ToListAsync();

        return Ok(muscles);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetMuscleById(int id)
    {
        var muscle = await _context.Muscles
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new
            {
                m.Id,
                m.Name,
                m.Description,
                m.Location,
                m.MuscleGroupId
            })
            .FirstOrDefaultAsync();

        if (muscle == null)
        {
            return NotFound("Мышца не найдена");
        }

        return Ok(muscle);
    }

    public record CreateMuscleRequest(
        string Name,
        string Description,
        string Location,
        int MuscleGroupId
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateMuscle(
        [FromBody] CreateMuscleRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название мышцы");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание мышцы");
        }

        if (string.IsNullOrWhiteSpace(request.Location))
        {
            return BadRequest("Укажите расположение мышцы");
        }

        var muscleGroupExists = await _context.MuscleGroups
            .AnyAsync(g => g.Id == request.MuscleGroupId);

        if (!muscleGroupExists)
        {
            return BadRequest("Указанная группа мышц не существует");
        }

        var muscle = new Muscle
        {
            Name = request.Name,
            Description = request.Description,
            Location = request.Location,
            MuscleGroupId = request.MuscleGroupId
        };

        _context.Muscles.Add(muscle);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetMuscleById),
            new { id = muscle.Id },
            new
            {
                muscle.Id,
                muscle.Name,
                muscle.Description,
                muscle.Location,
                muscle.MuscleGroupId
            });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateMuscle(
        int id,
        [FromBody] CreateMuscleRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название мышцы");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание мышцы");
        }

        if (string.IsNullOrWhiteSpace(request.Location))
        {
            return BadRequest("Укажите расположение мышцы");
        }

        var muscle = await _context.Muscles
            .FirstOrDefaultAsync(m => m.Id == id);

        if (muscle == null)
        {
            return NotFound("Мышца не найдена");
        }

        var muscleGroupExists = await _context.MuscleGroups
            .AnyAsync(g => g.Id == request.MuscleGroupId);

        if (!muscleGroupExists)
        {
            return BadRequest("Указанная группа мышц не существует");
        }

        muscle.Name = request.Name;
        muscle.Description = request.Description;
        muscle.Location = request.Location;
        muscle.MuscleGroupId = request.MuscleGroupId;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            muscle.Id,
            muscle.Name,
            muscle.Description,
            muscle.Location,
            muscle.MuscleGroupId
        });
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteMuscle(int id)
    {
        var muscle = await _context.Muscles
            .FirstOrDefaultAsync(m => m.Id == id);

        if (muscle == null)
        {
            return NotFound("Мышца не найдена");
        }

        _context.Muscles.Remove(muscle);

        await _context.SaveChangesAsync();

        return NoContent();
    }

}
