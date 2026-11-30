using System.Text.Json;
using LOGICA.Models;
using LOGICA.Models.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LOGICA.Interceptors;

public interface ICurrentUserService
{
    string GetCurrentUserName();
}

public class DefaultCurrentUserService : ICurrentUserService
{
    public string GetCurrentUserName() => "roberto.gomez@company.local";
}

public class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUserService _currentUserService;

    public AuditSaveChangesInterceptor(ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context == null)
            return await base.SavingChangesAsync(eventData, result, cancellationToken);

        var currentUser = _currentUserService.GetCurrentUserName();
        var now = DateTime.UtcNow;

        var auditEntries = new List<AuditEntry>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            // Ignorar la propia tabla de logs de auditoría o entidades sin cambios
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            // 1. Manejo Automático de Auditoría en IAuditableEntity
            if (entry.Entity is IAuditableEntity auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    auditable.CreatedAtUtc = now;
                    auditable.CreatedBy = currentUser;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.LastModifiedAtUtc = now;
                    auditable.LastModifiedBy = currentUser;
                }
            }

            // 2. Preparar Registro de Auditoría Detallado (Diff JSON)
            var auditEntry = new AuditEntry(entry)
            {
                TableName = entry.Metadata.GetTableName() ?? entry.Entity.GetType().Name,
                UserId = currentUser,
                TimestampUtc = now
            };

            // Detectar borrado lógico
            bool isSoftDelete = false;
            if (entry.Entity is ISoftDeletable && entry.State == EntityState.Modified)
            {
                var isDeletedProp = entry.Property("IsDeleted");
                if (isDeletedProp.IsModified && (bool)isDeletedProp.CurrentValue! == true)
                {
                    isSoftDelete = true;
                }
            }

            foreach (var property in entry.Properties)
            {
                // Ignorar RowVersion ya que son bytes de concurrencia
                if (property.Metadata.Name == "RowVersion")
                    continue;

                string propertyName = property.Metadata.Name;

                if (property.Metadata.IsPrimaryKey())
                {
                    auditEntry.KeyValues[propertyName] = property.CurrentValue ?? "0";
                    continue;
                }

                switch (entry.State)
                {
                    case EntityState.Added:
                        auditEntry.AuditType = "INSERT";
                        auditEntry.NewValues[propertyName] = property.CurrentValue!;
                        break;

                    case EntityState.Deleted:
                        auditEntry.AuditType = "DELETE";
                        auditEntry.OldValues[propertyName] = property.OriginalValue!;
                        break;

                    case EntityState.Modified:
                        if (property.IsModified)
                        {
                            auditEntry.ChangedColumns.Add(propertyName);
                            auditEntry.AuditType = isSoftDelete ? "SOFT_DELETE" : "UPDATE";
                            auditEntry.OldValues[propertyName] = property.OriginalValue!;
                            auditEntry.NewValues[propertyName] = property.CurrentValue!;
                        }
                        break;
                }
            }

            auditEntries.Add(auditEntry);
        }

        // Agregar los logs antes de persistir para que compartan la misma transacción
        foreach (var auditEntry in auditEntries)
        {
            context.Set<AuditLog>().Add(auditEntry.ToAuditLog());
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}

internal class AuditEntry
{
    public AuditEntry(EntityEntry entry)
    {
        Entry = entry;
    }

    public EntityEntry Entry { get; }
    public string TableName { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string AuditType { get; set; } = "UPDATE";
    public DateTime TimestampUtc { get; set; }
    public Dictionary<string, object> KeyValues { get; } = new();
    public Dictionary<string, object> OldValues { get; } = new();
    public Dictionary<string, object> NewValues { get; } = new();
    public List<string> ChangedColumns { get; } = new();

    public AuditLog ToAuditLog()
    {
        var primaryKey = KeyValues.Count > 0 ? string.Join(",", KeyValues.Values) : "0";

        return new AuditLog
        {
            EntityName = TableName,
            EntityId = primaryKey,
            ActionType = AuditType,
            UserId = UserId,
            TimestampUtc = TimestampUtc,
            OldValues = OldValues.Count == 0 ? null : JsonSerializer.Serialize(OldValues),
            NewValues = NewValues.Count == 0 ? null : JsonSerializer.Serialize(NewValues),
            AffectedColumns = ChangedColumns.Count == 0 ? null : JsonSerializer.Serialize(ChangedColumns)
        };
    }
}
