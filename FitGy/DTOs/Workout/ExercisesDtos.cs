namespace FitGy.DTOs;

public record CreateExerciseRequest(
    string Name,
    string Description,
    string ExecutionTechnique,
    string DifficultyLevel,
    string Status,
    bool IsBodyweight = false,
    List<int>? PrimaryMuscleIds = null,
    List<int>? SecondaryMuscleIds = null,
    List<int>? EquipmentIds = null);
