using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FitGy.Data;
using FitGy.Models;
using FitGy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/progress")]
public sealed class ProgressController(
    FitGyDbContext db,
    WorkoutStatisticsService workoutStatistics,
    NutritionProgressService nutritionProgress) : ControllerBase
{
    public sealed record SaveMeasurementRequest(
        DateOnly Date,
        decimal? WeightKg,
        decimal? ChestCm,
        decimal? WaistCm,
        decimal? HipsCm,
        decimal? BicepsCm,
        decimal? ThighCm,
        decimal? NeckCm,
        [MaxLength(500)] string? Notes);

    public sealed record MeasurementResponse(
        int Id, DateOnly Date, decimal? WeightKg,
        decimal? ChestCm, decimal? WaistCm, decimal? HipsCm,
        decimal? BicepsCm, decimal? ThighCm, decimal? NeckCm,
        string? Notes, DateTime UpdatedAtUtc);

    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private static MeasurementResponse ToResponse(BodyMeasurement m) => new(
        m.Id, m.Date, m.WeightKg, m.ChestCm, m.WaistCm, m.HipsCm,
        m.BicepsCm, m.ThighCm, m.NeckCm, m.Notes, m.UpdatedAtUtc);

    private static string? Validate(SaveMeasurementRequest request)
    {
        if (request.Date == default)
            return "Укажи дату измерения.";
        if (request.Date > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
            return "Нельзя сохранять измерения на далёкую будущую дату.";
        if (request.WeightKg is null && request.ChestCm is null &&
            request.WaistCm is null && request.HipsCm is null &&
            request.BicepsCm is null && request.ThighCm is null && request.NeckCm is null)
            return "Заполни хотя бы один показатель.";
        static bool Valid(decimal? value, decimal min, decimal max) =>
            !value.HasValue || (value.Value >= min && value.Value <= max &&
                decimal.Round(value.Value, 2) == value.Value);
        if (!Valid(request.WeightKg, 20, 500)) return "Вес должен быть от 20 до 500 кг (до 2 знаков после запятой).";
        if (!Valid(request.ChestCm, 20, 250)) return "Обхват груди должен быть от 20 до 250 см.";
        if (!Valid(request.WaistCm, 20, 250)) return "Обхват талии должен быть от 20 до 250 см.";
        if (!Valid(request.HipsCm, 20, 300)) return "Обхват бёдер должен быть от 20 до 300 см.";
        if (!Valid(request.BicepsCm, 10, 100)) return "Обхват бицепса должен быть от 10 до 100 см.";
        if (!Valid(request.ThighCm, 10, 150)) return "Обхват бедра должен быть от 10 до 150 см.";
        if (!Valid(request.NeckCm, 10, 100)) return "Обхват шеи должен быть от 10 до 100 см.";
        return null;
    }

    private static void Apply(BodyMeasurement m, SaveMeasurementRequest request)
    {
        m.Date = request.Date;
        m.WeightKg = request.WeightKg;
        m.ChestCm = request.ChestCm;
        m.WaistCm = request.WaistCm;
        m.HipsCm = request.HipsCm;
        m.BicepsCm = request.BicepsCm;
        m.ThighCm = request.ThighCm;
        m.NeckCm = request.NeckCm;
        m.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        m.UpdatedAtUtc = DateTime.UtcNow;
    }

    [HttpGet("measurements")]
    public async Task<IActionResult> Measurements(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery, Range(0, 1000000)] int skip = 0,
        [FromQuery, Range(1, 500)] int take = 100, CancellationToken ct = default)
    {
        if (UserId is not { } userId) return Unauthorized();
        if (from > to) return BadRequest("Дата начала позже даты окончания.");
        var query = db.BodyMeasurements.AsNoTracking().Where(m => m.UserId == userId);
        if (from.HasValue) query = query.Where(m => m.Date >= from.Value);
        if (to.HasValue) query = query.Where(m => m.Date <= to.Value);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(m => m.Date).ThenByDescending(m => m.Id)
            .Skip(skip).Take(take).ToListAsync(ct);
        return Ok(new { Total = total, Skip = skip, Take = take, Items = rows.Select(ToResponse).ToArray() });
    }

    [HttpGet("measurements/{id:int}")]
    public async Task<IActionResult> Measurement(int id, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var m = await db.BodyMeasurements.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        return m == null ? NotFound() : Ok(ToResponse(m));
    }

    [HttpPost("measurements")]
    public async Task<IActionResult> Create(SaveMeasurementRequest request, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var error = Validate(request);
        if (error != null) return BadRequest(error);
        var m = new BodyMeasurement { UserId = userId };
        Apply(m, request);
        db.BodyMeasurements.Add(m);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict("За эту дату уже есть измерение. Измени существующую запись."); }
        return CreatedAtAction(nameof(Measurement), new { id = m.Id }, ToResponse(m));
    }

    [HttpPut("measurements/{id:int}")]
    public async Task<IActionResult> Update(int id, SaveMeasurementRequest request, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var error = Validate(request);
        if (error != null) return BadRequest(error);
        var m = await db.BodyMeasurements.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        if (m == null) return NotFound();
        Apply(m, request);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        { return Conflict("За эту дату уже есть другое измерение."); }
        return Ok(ToResponse(m));
    }

    [HttpDelete("measurements/{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var m = await db.BodyMeasurements.SingleOrDefaultAsync(x => x.Id == id && x.UserId == userId, ct);
        if (m == null) return NotFound();
        db.BodyMeasurements.Remove(m);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("weight-trend")]
    public async Task<IActionResult> WeightTrend([FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = from ?? end.AddDays(-89);
        if (InvalidRange(start, end)) return BadRequest("Период должен составлять от 1 до 366 дней.");
        var values = await db.BodyMeasurements.AsNoTracking()
            .Where(m => m.UserId == userId && m.Date >= start && m.Date <= end && m.WeightKg != null)
            .OrderBy(m => m.Date).Select(m => new { m.Date, m.WeightKg }).ToListAsync(ct);
        var change = values.Count < 2 ? (decimal?)null : values[^1].WeightKg - values[0].WeightKg;
        return Ok(new { From = start, To = end, Points = values, ChangeKg = change });
    }

    [HttpGet("workouts")]
    public async Task<IActionResult> WorkoutStats([FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = from ?? end.AddDays(-27);
        if (InvalidRange(start, end)) return BadRequest("Период должен составлять от 1 до 366 дней.");
        return Ok(await workoutStatistics.GetStatisticsAsync(userId, start, end, ct));
    }

    [HttpGet("records")]
    public async Task<IActionResult> PersonalRecords([FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        if (from > to) return BadRequest("Дата начала позже даты окончания.");
        return Ok(await workoutStatistics.GetRecordsAsync(userId, from, to, ct));
    }

    [HttpGet("exercises/{exerciseId:int}/trend")]
    public async Task<IActionResult> ExerciseTrend(int exerciseId, [FromQuery] DateOnly from,
        [FromQuery] DateOnly to, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        if (exerciseId <= 0 || from == default || InvalidRange(from, to))
            return BadRequest("Укажите упражнение и период от 1 до 366 дней.");
        return Ok(await workoutStatistics.GetExerciseTrendAsync(userId, exerciseId, from, to, ct));
    }

    [HttpGet("nutrition")]
    public async Task<IActionResult> Nutrition([FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to, CancellationToken ct)
    {
        if (UserId is not { } userId) return Unauthorized();
        var end = to ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = from ?? end.AddDays(-27);
        if (InvalidRange(start, end)) return BadRequest("Период должен составлять от 1 до 366 дней.");
        return Ok(await nutritionProgress.GetAsync(userId, start, end, ct));
    }

    private static bool InvalidRange(DateOnly start, DateOnly end) =>
        start > end || end.DayNumber - start.DayNumber > 365;
}
