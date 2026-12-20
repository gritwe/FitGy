using FitGy.DTOs;
using System.Security.Claims;
using FitGy.Data;
using FitGy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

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

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        try
        {
            var settings = await context.TrainingSettings.AsNoTracking()
                .SingleOrDefaultAsync(s => s.UserId == userId, cancellationToken);
            return settings is null ? NotFound("Анкета тренировок ещё не заполнена.") : Ok(ToResponse(settings));
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UndefinedColumn &&
            error.MessageText.Contains(nameof(TrainingSettings.ExcludedExerciseIds), StringComparison.Ordinal))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                code = "training_settings_migration_required",
                message = "База данных ещё не обновлена. Примените миграцию AddExcludedExerciseIds и повторите загрузку анкеты."
            });
        }
    }

    [HttpGet("exercise-options")]
    public async Task<IActionResult> ExerciseOptions(CancellationToken cancellationToken) =>
        Ok(await context.Exercises.AsNoTracking().OrderBy(exercise => exercise.Name)
            .ThenBy(exercise => exercise.Id)
            .Select(exercise => new { exercise.Id, exercise.Name, Active = exercise.Status.ToLower() == "active" })
            .ToListAsync(cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Save(
        [FromBody] SaveTrainingSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var goal = request.Goal?.Trim().ToLowerInvariant();
        var level = request.FitnessLevel?.Trim().ToLowerInvariant();
        var location = request.TrainingLocation?.Trim().ToLowerInvariant();
        if (location is not (null or "home" or "gym"))
            return BadRequest("Место тренировок должно быть home или gym.");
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

        if (equipmentIds.Length != 0 &&
            await context.Equipment.AsNoTracking()
                .CountAsync(x => equipmentIds.Contains(x.Id), cancellationToken) != equipmentIds.Length)
            return BadRequest("Некоторые ID оборудования отсутствуют в справочнике.");

        var excludedExerciseIds = request.ExcludedExerciseIds ?? [];
        if (excludedExerciseIds.Length > 30 || excludedExerciseIds.Any(id => id <= 0) ||
            excludedExerciseIds.Distinct().Count() != excludedExerciseIds.Length)
            return BadRequest("Выберите до 30 уникальных упражнений для исключения.");

        if (excludedExerciseIds.Length > 0 &&
            await context.Exercises.AsNoTracking()
                .CountAsync(exercise => excludedExerciseIds.Contains(exercise.Id), cancellationToken) != excludedExerciseIds.Length)
            return BadRequest("Одно из выбранных упражнений удалено из справочника. Уберите его из списка исключений.");

        days = days.Order().ToArray();
        equipmentIds = equipmentIds.Order().ToArray();
        excludedExerciseIds = excludedExerciseIds.Order().ToArray();
        var updatedAtUtc = DateTime.UtcNow;

        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "TrainingSettings"
                ("UserId", "Goal", "FitnessLevel", "DaysPerWeek", "SessionDurationMinutes",
                 "TrainingDays", "EquipmentIds", "ExcludedExerciseIds", "TrainingLocation", "UpdatedAtUtc")
            VALUES ({userId}, {goal}, {level}, {request.DaysPerWeek},
                    {request.SessionDurationMinutes}, {days}, {equipmentIds}, {excludedExerciseIds}, {location}, {updatedAtUtc})
            ON CONFLICT ("UserId") DO UPDATE SET
                "Goal" = EXCLUDED."Goal",
                "FitnessLevel" = EXCLUDED."FitnessLevel",
                "DaysPerWeek" = EXCLUDED."DaysPerWeek",
                "SessionDurationMinutes" = EXCLUDED."SessionDurationMinutes",
                "TrainingDays" = EXCLUDED."TrainingDays",
                "EquipmentIds" = EXCLUDED."EquipmentIds",
                "ExcludedExerciseIds" = CASE WHEN {request.ExcludedExerciseIds is not null}
                    THEN EXCLUDED."ExcludedExerciseIds" ELSE "TrainingSettings"."ExcludedExerciseIds" END,
                "TrainingLocation" = COALESCE(EXCLUDED."TrainingLocation", "TrainingSettings"."TrainingLocation"),
                "UpdatedAtUtc" = EXCLUDED."UpdatedAtUtc"
            """, cancellationToken);

        var saved = await context.TrainingSettings.AsNoTracking()
            .SingleAsync(s => s.UserId == userId, cancellationToken);
        return Ok(ToResponse(saved));
    }

    private static object ToResponse(TrainingSettings s) => new
    {
        s.Goal,
        s.FitnessLevel,
        s.TrainingLocation,
        s.DaysPerWeek,
        s.SessionDurationMinutes,
        s.TrainingDays,
        s.EquipmentIds,
        s.ExcludedExerciseIds,
        s.UpdatedAtUtc
    };
}
