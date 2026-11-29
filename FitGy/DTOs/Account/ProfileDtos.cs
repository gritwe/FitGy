using System.ComponentModel.DataAnnotations;

namespace FitGy.DTOs;

public record CreateProfileRequest(
    decimal Height,
    decimal Weight,
    string FitnessLevel,
    int TrainingFrequency,
    string AvailableEquipment,
    string? TrainingGoal = null
);

public record UpdateProfileRequest(
    decimal Height,
    decimal Weight,
    string FitnessLevel,
    int TrainingFrequency,
    string AvailableEquipment,
    string? TrainingGoal = null
);

public record PersonalDetailsRequest(
    [Required, StringLength(120)] string FullName,
    [Required, StringLength(100)] string Login,
    DateOnly BirthDate,
    [Required, StringLength(20)] string Gender);
