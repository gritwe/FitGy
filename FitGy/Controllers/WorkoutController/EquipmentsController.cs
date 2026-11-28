using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FitGy.Controllers;

[ApiController]
[Route("api/equipments")]
public class EquipmentsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public EquipmentsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetEquipments()
    {
        var equipments = await _context.Equipments
            .AsNoTracking()
            .OrderBy(e => e.Name)
            .ToListAsync();

        return Ok(equipments);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetEquipmentById(int id)
    {
        var equipment = await _context.Equipments
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id);

        if (equipment == null)
        {
            return NotFound("Оборудование не найдено");
        }

        return Ok(equipment);
    }

    public record CreateEquipmentRequest(
        string Name,
        string Description,
        string Type
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateEquipment(
        [FromBody] CreateEquipmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название оборудования");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание оборудования");
        }

        if (string.IsNullOrWhiteSpace(request.Type))
        {
            return BadRequest("Укажите тип оборудования");
        }

        var equipment = new Equipment
        {
            Name = request.Name,
            Description = request.Description,
            Type = request.Type
        };

        _context.Equipments.Add(equipment);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetEquipmentById),
            new { id = equipment.Id },
            equipment);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateEquipment(
        int id,
        [FromBody] CreateEquipmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название оборудования");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание оборудования");
        }

        if (string.IsNullOrWhiteSpace(request.Type))
        {
            return BadRequest("Укажите тип оборудования");
        }

        var equipment = await _context.Equipments
            .FirstOrDefaultAsync(e => e.Id == id);

        if (equipment == null)
        {
            return NotFound("Оборудование не найдено");
        }

        equipment.Name = request.Name;
        equipment.Description = request.Description;
        equipment.Type = request.Type;

        await _context.SaveChangesAsync();

        return Ok(equipment);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteEquipment(int id)
    {
        var equipment = await _context.Equipments
            .FirstOrDefaultAsync(e => e.Id == id);

        if (equipment == null)
        {
            return NotFound("Оборудование не найдено");
        }

        if (await _context.TrainingSettings.AnyAsync(settings => settings.EquipmentIds.Contains(id)))
            return Conflict("Инвентарь указан в анкете тренировок пользователя.");
        _context.Equipments.Remove(equipment);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return Conflict("Инвентарь используется в упражнении.");
        }

        return NoContent();
    }

}
