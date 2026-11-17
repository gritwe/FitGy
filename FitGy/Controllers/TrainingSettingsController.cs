using System.Security.Claims;
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FitGy.Controllers;

[ApiController]
[Authorize]
[Route("api/training-settings")]
public sealed class TrainingSettingsController(FitGyDbContext context) : ControllerBase
{
    private static readonly HashSet<string> Goals = new(StringComparer.Ordinal)
    {
        "general-fitness", "muscle-gain", "strength", "weight-loss", "endurance"
    };

    private static readonly HashSet<string> Levels = new(StringComparer.Ordinal)
    {
        "beginner", "intermediate", "advanced"
    };

    // 1 = понедельник, ..., 7 = воскресенье.
    public sealed record SaveTrainingSettingsRequest(
        string? Goal,
        string? FitnessLevel,
        int DaysPerWeek,
        int SessionDurationMinutes,
        int[]? TrainingDays,
        int[]? EquipmentIds,
        string[]? Restrictions);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var settings = await context.TrainingSettings.AsNoTracking()
            .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);

        return settings is null ? NotFound("Анкета тренировок ещё не заполнена.") : Ok(ToResponse(settings));
    }

    [HttpPut]
    public async Task<IActionResult> Save(
        [FromBody] SaveTrainingSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var goal = request.Goal?.Trim().ToLowerInvariant();
        var level = request.FitnessLevel?.Trim().ToLowerInvariant();
        if (goal is null || !Goals.Contains(goal))
            return BadRequest(new { error = "Недопустимая цель.", allowed = Goals.Order().ToArray() });
        if (level is null || !Levels.Contains(level))
            return BadRequest(new { error = "Недопустимый уровень подготовки.", allowed = Levels.Order().ToArray() });
        if (request.DaysPerWeek is < 1 or > 7)
            return BadRequest("Частота тренировок должна быть от 1 до 7 дней в неделю.");
        if (request.SessionDurationMinutes is < 15 or > 180)
            return BadRequest("Продолжительность тренировки должна быть от 15 до 180 минут.");

        var days = request.TrainingDays ?? [];
        if (days.Length != request.DaysPerWeek || days.Any(day => day is < 1 or > 7)
            || days.Distinct().Count() != days.Length)
            return BadRequest("TrainingDays: уникальные числа от 1 до 7; количество должно совпадать с DaysPerWeek.");

        var equipmentIds = request.EquipmentIds ?? [];
        if (equipmentIds.Length > 100 || equipmentIds.Any(id => id <= 0)
            || equipmentIds.Distinct().Count() != equipmentIds.Length)
            return BadRequest("EquipmentIds: не более 100 уникальных положительных идентификаторов.");

        // Нельзя ссылаться на оборудование, отсутствующее в справочнике.
        if (equipmentIds.Length != 0 &&
            await context.Equipments.AsNoTracking()
                .CountAsync(x => equipmentIds.Contains(x.Id), cancellationToken) != equipmentIds.Length)
            return BadRequest("Некоторые ID оборудования отсутствуют в справочнике.");

        var rawRestrictions = request.Restrictions ?? [];
        if (rawRestrictions.Length > 30 || rawRestrictions.Any(x => x is null))
            return BadRequest("Ограничений должно быть не более 30, значения не могут быть null.");
        var restrictions = rawRestrictions
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (restrictions.Any(x => x.Length > 200))
            return BadRequest("Каждое ограничение должно содержать не более 200 символов.");

        days = days.Order().ToArray();
        equipmentIds = equipmentIds.Order().ToArray();
        var updatedAtUtc = DateTime.UtcNow;

        // Атомарный UPSERT: два параллельных сохранения не создадут дубликаты.
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "TrainingSettings"
                ("UserId", "Goal", "FitnessLevel", "DaysPerWeek", "SessionDurationMinutes",
                 "TrainingDays", "EquipmentIds", "Restrictions", "UpdatedAtUtc")
            VALUES ({userId}, {goal}, {level}, {request.DaysPerWeek},
                    {request.SessionDurationMinutes}, {days}, {equipmentIds}, {restrictions}, {updatedAtUtc})
            ON CONFLICT ("UserId") DO UPDATE SET
                "Goal" = EXCLUDED."Goal",
                "FitnessLevel" = EXCLUDED."FitnessLevel",
                "DaysPerWeek" = EXCLUDED."DaysPerWeek",
                "SessionDurationMinutes" = EXCLUDED."SessionDurationMinutes",
                "TrainingDays" = EXCLUDED."TrainingDays",
                "EquipmentIds" = EXCLUDED."EquipmentIds",
                "Restrictions" = EXCLUDED."Restrictions",
                "UpdatedAtUtc" = EXCLUDED."UpdatedAtUtc"
            """, cancellationToken);

        return Ok(ToResponse(new TrainingSettings
        {
            UserId = userId,
            Goal = goal,
            FitnessLevel = level,
            DaysPerWeek = request.DaysPerWeek,
            SessionDurationMinutes = request.SessionDurationMinutes,
            TrainingDays = days,
            EquipmentIds = equipmentIds,
            Restrictions = restrictions,
            UpdatedAtUtc = updatedAtUtc
        }));
    }

    private static object ToResponse(TrainingSettings s) => new
    {
        s.Goal,
        s.FitnessLevel,
        s.DaysPerWeek,
        s.SessionDurationMinutes,
        s.TrainingDays,
        s.EquipmentIds,
        s.Restrictions,
        s.UpdatedAtUtc
    };
}
