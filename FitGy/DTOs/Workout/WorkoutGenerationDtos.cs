using FitGy.Services;

namespace FitGy.DTOs;

public sealed record GenerateRequest(DateOnly StartDate, int Weeks = WorkoutSchedulingService.DefaultProgramWeeks,
    int Variant = 0, string? PreviewToken = null, bool Deload = false, string? Scheme = null);
