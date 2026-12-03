using FitGy.Services;

namespace FitGy.DTOs;

public sealed record GenerateRequest(DateOnly StartDate, int Weeks = WorkoutSchedulingService.DefaultProgramWeeks,
    string? PreviewToken = null);
