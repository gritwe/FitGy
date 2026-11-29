namespace FitGy.DTOs;

public record CreateMuscleRequest(
    string Name,
    string Description,
    string Location,
    int MuscleGroupId
);
