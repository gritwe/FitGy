namespace FitGy.DTOs;

public record StartWorkoutRequest(int WorkoutId);

public record WorkoutSessionResponse(
    int Id,
    int WorkoutId,
    DateTime StartedAtUtc,
    DateTime? CompletedAtUtc,
    string Status,
    string? CompletionMode
);

public record SaveWorkoutSetRequest(
    int SetNumber,
    int Repetitions,
    decimal? Weight,
    int? DurationSeconds,
    bool IsCompleted,
    int? RepsInReserve = null
);

public record SaveExerciseResultRequest(
    int ExerciseId,
    List<SaveWorkoutSetRequest> Sets
);
