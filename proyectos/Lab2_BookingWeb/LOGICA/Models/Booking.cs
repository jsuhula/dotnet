using LOGICA.Models.Common;

namespace LOGICA.Models;

public class Booking : ISoftDeletable, IAuditableEntity
{
    public long Id { get; set; }
    public string BookingReference { get; set; } = Guid.NewGuid().ToString();
    public int ResourceId { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Purpose { get; set; }
    public DateTime StartDateTimeUtc { get; set; }
    public DateTime EndDateTimeUtc { get; set; }
    public string Status { get; set; } = "Confirmed"; // Confirmed, PendingApproval, Cancelled, Completed

    // Campos de Auditoría
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? LastModifiedAtUtc { get; set; }
    public string? LastModifiedBy { get; set; }

    // Borrado Lógico (Soft-Delete)
    public bool IsDeleted { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    // Control de Concurrencia Optimista
    public byte[] RowVersion { get; set; } = null!;

    public virtual Resource Resource { get; set; } = null!;
    public virtual User User { get; set; } = null!;
}
