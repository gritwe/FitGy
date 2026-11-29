namespace FitGy.DTOs;

public record CreateEquipmentRequest(
    string Name,
    string Description,
    string Type
);
