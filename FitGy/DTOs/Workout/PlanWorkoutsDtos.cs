namespace FitGy.DTOs;

public record SavePlanWorkoutRequest(
    int Sets,
    int Repetitions,
    decimal? Weight,
    int WorkoutId,
    int ExerciseId,
    int Order = 0,
    int RestSeconds = 90,
    bool IsWarmup = false,
    string? Notes = null
);

public record PlanWorkoutResponse(
    int Id,
    int Sets,
    int Repetitions,
    decimal? Weight,
    int WorkoutId,
    int ExerciseId,
    int Order,
    int RestSeconds,
    bool IsWarmup,
    string? Notes,
    int? RepetitionsMax = null,
    int? RepsInReserve = null
);
