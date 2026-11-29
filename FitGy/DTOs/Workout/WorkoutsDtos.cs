namespace FitGy.DTOs;

public record CreateWorkoutRequest(
    DateOnly Date,
    int DurationMinutes,
    int SequenceNumber,
    string Status,
    int WorkoutProgramId
);

public record WorkoutResponse(
    int Id,
    DateOnly Date,
    int DurationMinutes,
    int SequenceNumber,
    string Status,
    int WorkoutProgramId
);
