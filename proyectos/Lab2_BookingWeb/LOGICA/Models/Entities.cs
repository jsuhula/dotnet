using LOGICA.Models.Common;

namespace LOGICA.Models;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual ICollection<Resource> Resources { get; set; } = new List<Resource>();
}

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

    // Auditoría
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "SYSTEM";
    public DateTime? LastModifiedAtUtc { get; set; }
    public string? LastModifiedBy { get; set; }

    // Soft-Delete
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    // Concurrencia Optimista
    public byte[] RowVersion { get; set; } = null!;

    public virtual Category Category { get; set; } = null!;
    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Role { get; set; } = "Employee";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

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

    // Auditoría
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? LastModifiedAtUtc { get; set; }
    public string? LastModifiedBy { get; set; }

    // Soft-Delete
    public bool IsDeleted { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    // Concurrencia Optimista
    public byte[] RowVersion { get; set; } = null!;

    public virtual Resource Resource { get; set; } = null!;
    public virtual User User { get; set; } = null!;
}

public class AuditLog
{
    public long Id { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty; // INSERT, UPDATE, DELETE, SOFT_DELETE
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? AffectedColumns { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
}
