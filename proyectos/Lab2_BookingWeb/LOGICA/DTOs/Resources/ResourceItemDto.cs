namespace LOGICA.DTOs.Resources;

public record ResourceItemDto(
    int Id,
    int CategoryId,
    string CategoryName,
    string Code,
    string Name,
    string Location,
    int Capacity,
    bool RequiresApproval,
    bool IsAvailable
);
