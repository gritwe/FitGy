using System.Security.Claims;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/workout-generation")]
public sealed class WorkoutGenerationController(WorkoutGenerationService generation) : ControllerBase
{
    public sealed record GenerateRequest(DateOnly StartDate, int Weeks = WorkoutSchedulingService.DefaultProgramWeeks,
        int Variant = 0, string? PreviewToken = null, bool Deload = false, string? Scheme = null);

    [HttpGet("preview")]
    public async Task<IActionResult> Preview([FromQuery] DateOnly? startDate, CancellationToken ct,
        [FromQuery] int weeks = WorkoutSchedulingService.DefaultProgramWeeks, [FromQuery] int variant = 0,
        [FromQuery] bool deload = false, [FromQuery] string? scheme = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Valid(startDate, weeks) || variant < 0)
            return BadRequest("Укажите корректную дату начала, период от 1 до 8 недель и неотрицательный номер варианта.");
        if (deload && weeks < 2) return BadRequest("Для разгрузки в конце выберите период от двух недель.");
        if (!WorkoutGenerationService.SupportsScheme(scheme)) return BadRequest("Выберите доступную схему тренировок.");
        try { return Ok(await generation.PreviewAsync(userId, startDate!.Value, ct, weeks, variant, deload, scheme)); }
        catch (GenerationException ex) { return Conflict(ex.Message); }
    }

    [HttpPost]
    public async Task<IActionResult> Generate([FromBody] GenerateRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();
        if (!Valid(request.StartDate, request.Weeks) || request.Variant < 0)
            return BadRequest("Укажите корректную дату начала, период от 1 до 8 недель и неотрицательный номер варианта.");
        if (request.Deload && request.Weeks < 2) return BadRequest("Для разгрузки в конце выберите период от двух недель.");
        if (!WorkoutGenerationService.SupportsScheme(request.Scheme)) return BadRequest("Выберите доступную схему тренировок.");
        if (request.PreviewToken is { Length: not 64 })
            return BadRequest("Обновите предварительный просмотр перед сохранением.");
        try
        {
            var result = await generation.GenerateAsync(userId, request.StartDate, ct,
                request.Weeks, request.Variant, request.PreviewToken, request.Deload, request.Scheme);
            return Created($"/api/workout-programs/{result.ProgramId}", result);
        }
        catch (GenerationException ex) { return Conflict(ex.Message); }
    }

    private static bool Valid(DateOnly? date, int weeks) =>
        date.HasValue && WorkoutSchedulingService.IsValidStartDate(date.Value, weeks);
}
