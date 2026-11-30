namespace LOGICA.DTOs;

public record CategoryDto(
    int Id,
    string Name,
    string? Description
);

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

public class CreateBookingDto
{
    public int ResourceId { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public DateTime StartDateTimeLocal { get; set; } = DateTime.Today.AddHours(9);
    public DateTime EndDateTimeLocal { get; set; } = DateTime.Today.AddHours(11);
}

public record BookingItemDto(
    long Id,
    string BookingReference,
    int ResourceId,
    string ResourceCode,
    string ResourceName,
    int UserId,
    string UserEmail,
    string Title,
    string? Purpose,
    DateTime StartDateTimeUtc,
    DateTime EndDateTimeUtc,
    string Status,
    DateTime CreatedAtUtc,
    string CreatedBy,
    bool IsDeleted,
    string? CancellationReason
);

public class CancelBookingDto
{
    public long BookingId { get; set; }
    public string Reason { get; set; } = string.Empty;
}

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
