using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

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
