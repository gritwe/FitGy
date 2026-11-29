namespace FitGy.DTOs;

public record CreateMuscleGroupRequest(
    string Name,
    string Description,
    string Location
);
