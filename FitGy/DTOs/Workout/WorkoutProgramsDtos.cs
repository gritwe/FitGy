namespace FitGy.DTOs;

public record WorkoutProgramResponse(
    int Id,
    string Name,
    string Goal,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkoutsPerWeek,
    string Status,
    bool IsArchived
);

public record CreateWorkoutProgramRequest(
    string Name,
    string Goal,
    DateOnly StartDate,
    DateOnly EndDate,
    int WorkoutsPerWeek,
    string Status
);
