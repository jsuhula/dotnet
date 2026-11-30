namespace LOGICA.DTOs.Bookings;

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
