
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Route("api/recepts")]
public class ReceptsController : ControllerBase
{
    private readonly FitGyDbContext _context;

    public ReceptsController(FitGyDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetRecepts()
    {
        var recepts = await _context.Recepts
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync();

        return Ok(recepts);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetReceptById(int id)
    {
        var recept = await _context.Recepts
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recept == null)
        {
            return NotFound("Рецепт не найден");
        }

        return Ok(recept);
    }


    public record CreateReceptRequest(
        string Name,
        string Description,
        string CookingMethod,
        int CookingTimeMinutes,
        decimal Calories,
        decimal Proteins,
        decimal Fats,
        decimal Carbohydrates
    );

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateRecept(
        [FromBody] CreateReceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название рецепта");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание рецепта");
        }

        if (string.IsNullOrWhiteSpace(request.CookingMethod))
        {
            return BadRequest("Укажите способ приготовления");
        }

        if (request.CookingTimeMinutes <= 0)
        {
            return BadRequest("Время приготовления должно быть больше нуля");
        }

        if (request.Calories < 0 ||
            request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Пищевая ценность не может быть отрицательной");
        }

        var recept = new Recept
        {
            Name = request.Name,
            Description = request.Description,
            CookingMethod = request.CookingMethod,
            CookingTimeMinutes = request.CookingTimeMinutes,
            Calories = request.Calories,
            Proteins = request.Proteins,
            Fats = request.Fats,
            Carbohydrates = request.Carbohydrates
        };

        _context.Recepts.Add(recept);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetReceptById),
            new { id = recept.Id },
            recept);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateRecept(
        int id,
        [FromBody] CreateReceptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Укажите название рецепта");
        }

        if (string.IsNullOrWhiteSpace(request.Description))
        {
            return BadRequest("Укажите описание рецепта");
        }

        if (string.IsNullOrWhiteSpace(request.CookingMethod))
        {
            return BadRequest("Укажите способ приготовления");
        }

        if (request.CookingTimeMinutes <= 0)
        {
            return BadRequest("Время приготовления должно быть больше нуля");
        }

        if (request.Calories < 0 ||
            request.Proteins < 0 ||
            request.Fats < 0 ||
            request.Carbohydrates < 0)
        {
            return BadRequest("Пищевая ценность не может быть отрицательной");
        }

        var recept = await _context.Recepts
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recept == null)
        {
            return NotFound("Рецепт не найден");
        }

        recept.Name = request.Name;
        recept.Description = request.Description;
        recept.CookingMethod = request.CookingMethod;
        recept.CookingTimeMinutes = request.CookingTimeMinutes;
        recept.Calories = request.Calories;
        recept.Proteins = request.Proteins;
        recept.Fats = request.Fats;
        recept.Carbohydrates = request.Carbohydrates;

        await _context.SaveChangesAsync();

        return Ok(recept);
    }


    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteRecept(int id)
    {
        var recept = await _context.Recepts
            .FirstOrDefaultAsync(r => r.Id == id);

        if (recept == null)
        {
            return NotFound("Рецепт не найден");
        }

        _context.Recepts.Remove(recept);

        await _context.SaveChangesAsync();

        return NoContent();
    }


}
