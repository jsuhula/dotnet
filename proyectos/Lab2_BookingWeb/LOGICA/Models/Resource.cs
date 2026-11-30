using LOGICA.Models.Common;

namespace LOGICA.Models;

public class Resource : ISoftDeletable, IAuditableEntity
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; } = 1;
    public bool RequiresApproval { get; set; }
    public bool IsAvailable { get; set; } = true;

    // Campos de Auditoría
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "SYSTEM";
    public DateTime? LastModifiedAtUtc { get; set; }
    public string? LastModifiedBy { get; set; }

    // Borrado Lógico (Soft-Delete)
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    // Control de Concurrencia Optimista
    public byte[] RowVersion { get; set; } = null!;

    public virtual Category Category { get; set; } = null!;
    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
