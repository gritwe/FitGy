namespace FitGy.DTOs;

public sealed record SaveTrainingSettingsRequest(
    string? Goal,
    string? FitnessLevel,
    int DaysPerWeek,
    int SessionDurationMinutes,
    int[]? TrainingDays,
    int[]? EquipmentIds,
    string? TrainingLocation = null,
    int[]? ExcludedExerciseIds = null);
