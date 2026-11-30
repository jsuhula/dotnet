namespace LOGICA.DTOs.Audit;

public record AuditLogItemDto(
    long Id,
    string EntityName,
    string EntityId,
    string ActionType,
    string? OldValues,
    string? NewValues,
    string? AffectedColumns,
    string UserId,
    DateTime TimestampUtc
);
