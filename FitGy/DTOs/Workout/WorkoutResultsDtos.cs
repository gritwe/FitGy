namespace FitGy.DTOs;

public record WorkoutResultResponse(
    int Id,
    int Sets,
    int Repetitions,
    decimal Weight,
    int DurationSeconds,
    int WorkoutId,
    int ExerciseId,
    int? WorkoutSessionId
);
