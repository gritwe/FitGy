using System;

namespace FitGy.Models;
public sealed class BodyMeasurement
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public decimal? WeightKg { get; set; }
    public decimal? ChestCm { get; set; }
    public decimal? WaistCm { get; set; }
    public decimal? HipsCm { get; set; }
    public decimal? BicepsCm { get; set; }
    public decimal? ThighCm { get; set; }
    public decimal? NeckCm { get; set; }
    public string? Notes { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
