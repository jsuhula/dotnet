# Guía de Resolución: Laboratorio 2 - Sistema Web de Reservas y Gestión

Esta guía proporciona la arquitectura de referencia, snippets de código clave y el paso a paso cronológico para implementar el **Laboratorio 2** dentro de una prueba técnica de **2 horas**.

---

## ⏱️ Hoja de Ruta de Ejecución (Timebox: 120 Minutos)

```
[00-15m] Setup MVC/Blazor   ──>  [15-35m] DbContext, Interceptor & Soft Delete
                                              │
[70-95m] Detección Solapamiento <── [35-70m] Auditoría Automática (JSON Diffs)
          │
[95-115m] Caching & UI Views    ──> [115-120m] Verificación & Pruebas
```

---

## Arquitectura del Proyecto: Separación en Capas (`WEB` y `LOGICA`)

La estructura recomendada para esta prueba técnica separa claramente la capa web/interfaz (`WEB`) de la capa de acceso a datos, modelos y lógica de negocio (`LOGICA`):

```
Lab2_BookingWeb.sln (o .slnx)
├── WEB/                 # Proyecto Web ASP.NET Core MVC (o Blazor)
│   ├── Controllers/     # Controladores Web (ResourcesController, BookingsController)
│   ├── Views/           # Vistas Razor / UI (Catálogo, Formulario de Reserva, Calendario)
│   ├── ViewModels/      # Modelos de vista para la UI (ResourceItemViewModel, CreateBookingVM)
│   ├── Program.cs       # Inyección de dependencias, DbContext, Cache y Pipeline HTTP
│   └── appsettings.json # Configuración (con cadena protegida/ofuscada)
│
└── LOGICA/              # Proyecto Class Library (.NET 8/9/10)
    ├── Data/            # BookingDbContext generado o configurado
    ├── Models/          # Entidades (Resource, Booking, Category, AuditLog, User)
    ├── Interceptors/    # AuditSaveChangesInterceptor (Auditoría automática JSON diffs)
    ├── Services/        # BookingService (Algoritmo de prevención de solapamientos)
    └── Security/        # CryptoHelper (Cifrado simétrico AES-256 de cadenas)
```

---

## Paso 1: Creación del Proyecto y Paquetes NuGet (Minutos 0 - 15)

Ejecuta en la terminal dentro de `practica_dotnet/proyectos/`:

```powershell
# 1. Crear solución y ambos proyectos (LOGICA y WEB)
mkdir Lab2_BookingWeb
cd Lab2_BookingWeb
dotnet new sln -n Lab2_BookingWeb
dotnet new classlib -n LOGICA
dotnet new mvc -n WEB
dotnet sln add LOGICA/LOGICA.csproj
dotnet sln add WEB/WEB.csproj

# 2. Agregar referencia de proyecto: WEB depende de LOGICA
dotnet add WEB/WEB.csproj reference LOGICA/LOGICA.csproj

# 3. Instalar paquetes de EF Core en LOGICA
cd LOGICA
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Tools

# 4. Instalar paquetes en WEB (Design, Caching y UI)
cd ../WEB
dotnet add package Microsoft.EntityFrameworkCore.Design
dotnet add package Microsoft.Extensions.Caching.Memory
```

---

### 📦 Diccionario de Paquetes NuGet (¿Para qué sirve cada uno y dónde va?)

En una entrevista técnica senior, es fundamental justificar por qué cada paquete se agrega a su capa correspondiente:

| Paquete NuGet | ¿En qué proyecto va? | ¿Para qué sirve? (Justificación Técnica) |
|---|---|---|
| **`Microsoft.EntityFrameworkCore.SqlServer`** | `LOGICA` | Es el **proveedor oficial de base de datos** para SQL Server / Azure SQL. Traduce árboles de expresiones LINQ a consultas T-SQL nativas, gestiona conexiones, transacciones, parámetros SQL y tipos específicos de SQL Server (`ROWVERSION`, `DATETIME2`, etc.). |
| **`Microsoft.EntityFrameworkCore.Tools`** | `LOGICA` | Proporciona los comandos de consola de administración de paquetes de Visual Studio (`Add-Migration`, `Update-Database`, `Scaffold-DbContext`). |
| **`Microsoft.EntityFrameworkCore.Design`** | `WEB` | **Componente de Tiempo de Diseño (*Design-Time*)**. Es **OBLIGATORIO** en el proyecto ejecutable de inicio (`WEB`) para que las herramientas de CLI (`dotnet ef`) puedan compilar e inspeccionar el ensamblado de arranque, descubrir el `DbContext`, leer la configuración de `Program.cs` y ejecutar migraciones o ingeniería inversa (*scaffold*). Se marca internamente con `PrivateAssets="all"`. |
| **`Microsoft.EntityFrameworkCore`** | `LOGICA` *(Transitivo)* | Es el **núcleo agnóstico del ORM**. Contiene el `DbContext`, el motor de Change Tracking (rastreo de cambios), la infraestructura de Interceptores (`SaveChangesInterceptor`), y las APIs fluidas de modelado (`ModelBuilder`). Se instala automáticamente como dependencia de `SqlServer`. |
| **`Microsoft.Extensions.Caching.Memory`** | `WEB` o `LOGICA` | Implementación de **caché en memoria RAM de alta velocidad** (`IMemoryCache`). Permite almacenar en memoria del proceso el catálogo de recursos y categorías con políticas de expiración absoluta, expiración deslizante e invalidación inmediata ante mutaciones (`_cache.Remove(...)`). |

---

## Paso 2: Protección y Ofuscación de la Cadena de Conexión

Para dar una excelente impresión técnica y proteger credenciales sensibles de la base de datos `BookingAllocationDb`:

### Opción A (Estándar Oficial): .NET Secret Manager (`User Secrets`)
Las credenciales nunca tocan el repositorio Git:

```powershell
cd WEB
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=BookingAllocationDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;MultipleActiveResultSets=true"
```
En `appsettings.json` dejas la plantilla genérica sin contraseñas:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=BookingAllocationDb;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

### Opción B: Ofuscación / Cifrado Simétrico (AES-256) con prefijo `ENC:`
Si deseas incluir la cadena ofuscada directamente en el archivo `appsettings.json`:

1. **Crear `LOGICA/Security/CryptoHelper.cs`**:
```csharp
using System.Security.Cryptography;
using System.Text;

namespace LOGICA.Security;

public static class CryptoHelper
{
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("B00k1ng_S3cur1ty_K3y_2026_N3t10!"); // 32 bytes (256 bits)
    private static readonly byte[] Iv = Encoding.UTF8.GetBytes("1234567890123456"); // 16 bytes

    public static string Encrypt(string plainText)
    {
        using var aes = Aes.Create();
        aes.Key = Key; aes.IV = Iv;
        using var encryptor = aes.CreateEncryptor();
        using var ms = new MemoryStream();
        using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
        using (var sw = new StreamWriter(cs)) sw.Write(plainText);
        return Convert.ToBase64String(ms.ToArray());
    }

    public static string Decrypt(string cipherText)
    {
        var buffer = Convert.FromBase64String(cipherText);
        using var aes = Aes.Create();
        aes.Key = Key; aes.IV = Iv;
        using var decryptor = aes.CreateDecryptor();
        using var ms = new MemoryStream(buffer);
        using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
        using var sr = new StreamReader(cs);
        return sr.ReadToEnd();
    }
}
```

2. **En `WEB/appsettings.json`, guardar la cadena cifrada**:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "ENC:AQAAANCMnd8BFdERjHoAwE/Cl+sBAAAA..."
  }
}
```

3. **En `WEB/Program.cs`, resolverla transparentemente**:
```csharp
var rawConn = builder.Configuration.GetConnectionString("DefaultConnection")!;
var connectionString = rawConn.StartsWith("ENC:")
    ? LOGICA.Security.CryptoHelper.Decrypt(rawConn[4..])
    : rawConn;

builder.Services.AddDbContext<BookingDbContext>((serviceProvider, options) =>
{
    var interceptor = serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>();
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
           .AddInterceptors(interceptor);
});
```

---

## Paso 3: Generación del Modelo vía Database First (Scaffold) o Code First (Minutos 15 - 35)

### Opción A (Recomendada): Database-First Scaffold con `dotnet ef`
Ejecuta el scaffold para generar automáticamente las entidades de `BookingAllocationDb` en `LOGICA`, omitiendo cadenas de texto en `OnConfiguring`:

```powershell
# Ejecutado desde la raíz de la solución (donde está Lab2_BookingWeb.sln):
dotnet ef dbcontext scaffold "Server=localhost;Database=BookingAllocationDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;" Microsoft.EntityFrameworkCore.SqlServer `
  --project LOGICA `
  --startup-project WEB `
  --output-dir Models `
  --context-dir Data `
  --context BookingDbContext `
  --no-onconfiguring `
  --force
```

> [!TIP]
> **Herramienta Visual (GUI)**:
> Puedes usar la extensión **EF Core Power Tools** en Visual Studio haciendo clic derecho sobre el proyecto `LOGICA` > *EF Core Power Tools* > *Reverse Engineer*. Te permite seleccionar visualmente las tablas con checkboxes (`Resources`, `Bookings`, `Categories`, `AuditLogs`, `Users`), configurar si usar Fluent API y omitir cadenas hardcodeadas.

### Opción B: Modelado Manual con Fluent API (Code-First)
Si modelas manualmente las entidades en `LOGICA/Models/`:

### Interfaces de Dominio
En `BookingWeb/Models/Common/`:
```csharp
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
    string? DeletedBy { get; set; }
}

public interface IAuditableEntity
{
    DateTime CreatedAtUtc { get; set; }
    string CreatedBy { get; set; }
    DateTime? LastModifiedAtUtc { get; set; }
    string? LastModifiedBy { get; set; }
}
```

### Entidades `Resource` y `Booking`
```csharp
namespace BookingWeb.Models;

public class Resource : ISoftDeletable, IAuditableEntity
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public bool RequiresApproval { get; set; }
    public bool IsAvailable { get; set; } = true;

    // Auditoría
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = "SYSTEM";
    public DateTime? LastModifiedAtUtc { get; set; }
    public string? LastModifiedBy { get; set; }

    // Soft Delete
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    // Concurrencia
    public byte[] RowVersion { get; set; } = null!;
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
    public string Status { get; set; } = "Confirmed";

    public DateTime CreatedAtUtc { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime? LastModifiedAtUtc { get; set; }
    public string? LastModifiedBy { get; set; }

    public bool IsDeleted { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletedBy { get; set; }

    public byte[] RowVersion { get; set; } = null!;
    public Resource? Resource { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string ActionType { get; set; } = string.Empty;
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? AffectedColumns { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime TimestampUtc { get; set; }
}
```

### Configuración en `BookingDbContext` con Global Query Filters
```csharp
public class BookingDbContext : DbContext
{
    public BookingDbContext(DbContextOptions<BookingDbContext> options) : base(options) { }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // CLAVE SENIOR: Global Query Filters para Soft Delete automático
        modelBuilder.Entity<Resource>().HasQueryFilter(r => !r.IsDeleted);
        modelBuilder.Entity<Booking>().HasQueryFilter(b => !b.IsDeleted);

        // Concurrencia optimista
        modelBuilder.Entity<Resource>().Property(r => r.RowVersion).IsRowVersion();
        modelBuilder.Entity<Booking>().Property(b => b.RowVersion).IsRowVersion();

        // NOTA: Si prefieres separar cada configuración en clases individuales con IEntityTypeConfiguration<T>,
        // puedes usar: modelBuilder.ApplyConfigurationsFromAssembly(typeof(BookingDbContext).Assembly);
    }
}
```

---

## Paso 3: Auditoría Transparente con EF Core Interceptors (Minutos 35 - 70)

Crea `AuditSaveChangesInterceptor.cs` en `Infrastructure/Interceptors/`:

```csharp
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using BookingWeb.Models;

public class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    public AuditSaveChangesInterceptor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context == null) return await base.SavingChangesAsync(eventData, result, cancellationToken);

        var currentUser = _httpContextAccessor.HttpContext?.User?.Identity?.Name ?? "web-user@company.local";
        var now = DateTime.UtcNow;

        var auditEntries = new List<AuditEntry>();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            // Manejo de IAuditableEntity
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

            // Preparación del log de auditoría
            var auditEntry = new AuditEntry(entry)
            {
                TableName = entry.Metadata.GetTableName() ?? entry.Entity.GetType().Name,
                UserId = currentUser,
                TimestampUtc = now
            };

            foreach (var property in entry.Properties)
            {
                string propertyName = property.Metadata.Name;
                if (property.Metadata.IsPrimaryKey())
                {
                    auditEntry.KeyValues[propertyName] = property.CurrentValue!;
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
                            auditEntry.AuditType = "UPDATE";
                            auditEntry.OldValues[propertyName] = property.OriginalValue!;
                            auditEntry.NewValues[propertyName] = property.CurrentValue!;
                        }
                        break;
                }
            }

            auditEntries.Add(auditEntry);
        }

        // Convertir y agregar a la tabla AuditLogs
        foreach (var item in auditEntries)
        {
            context.Set<AuditLog>().Add(item.ToAuditLog());
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
```

---

## Paso 4: Algoritmo de Detección de Solapamiento Temporal (Minutos 70 - 95)

En `BookingService.cs`:

```csharp
public class BookingService : IBookingService
{
    private readonly BookingDbContext _context;

    public BookingService(BookingDbContext context) => _context = context;

    public async Task<(bool Success, string? ErrorMessage)> CreateBookingAsync(CreateBookingViewModel model, CancellationToken ct)
    {
        // 1. Validar que la fecha final sea posterior a la de inicio
        if (model.EndDateTimeUtc <= model.StartDateTimeUtc)
            return (false, "La fecha de finalización debe ser posterior a la fecha de inicio.");

        // 2. Condición Matemática de Solapamiento en SQL Server:
        // Conflicto ocurre si: (Inicio_Existente < Fin_Nuevo) Y (Fin_Existente > Inicio_Nuevo)
        // El Global Query Filter (IsDeleted == false) se aplica automáticamente
        var hasConflict = await _context.Bookings
            .AsNoTracking()
            .AnyAsync(b => b.ResourceId == model.ResourceId
                        && b.Status != "Cancelled"
                        && b.StartDateTimeUtc < model.EndDateTimeUtc
                        && b.EndDateTimeUtc > model.StartDateTimeUtc,
                      ct);

        if (hasConflict)
        {
            return (false, "El recurso ya se encuentra reservado en el rango de horario seleccionado. Por favor seleccione otro horario o recurso.");
        }

        // 3. Crear y persistir la reserva
        var booking = new Booking
        {
            ResourceId = model.ResourceId,
            UserId = model.UserId,
            Title = model.Title,
            Purpose = model.Purpose,
            StartDateTimeUtc = model.StartDateTimeUtc,
            EndDateTimeUtc = model.EndDateTimeUtc,
            Status = "Confirmed"
        };

        _context.Bookings.Add(booking);
        await _context.SaveChangesAsync(ct); // El interceptor registrará automáticamente en AuditLogs

        return (true, null);
    }
}
```

---

## Paso 5: Implementación de Memory Caching con Invalidación (Minutos 95 - 115)

En `Controllers/ResourcesController.cs`:

```csharp
public class ResourcesController : Controller
{
    private readonly BookingDbContext _context;
    private readonly IMemoryCache _cache;
    private const string ResourceListCacheKey = "Resources_Active_List";

    public ResourcesController(BookingDbContext context, IMemoryCache cache)
    {
        _context = context;
        _cache = cache;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? categoryId)
    {
        // 1. Obtener desde Caché o cargar desde SQL Server si expiró
        var resources = await _cache.GetOrCreateAsync(ResourceListCacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            entry.SlidingExpiration = TimeSpan.FromMinutes(2);

            return await _context.Resources
                .AsNoTracking()
                .Include(r => r.Category)
                .Select(r => new ResourceItemViewModel
                {
                    Id = r.Id,
                    Code = r.Code,
                    Name = r.Name,
                    CategoryName = r.Category.Name,
                    Capacity = r.Capacity,
                    Location = r.Location,
                    IsAvailable = r.IsAvailable
                })
                .ToListAsync();
        });

        if (categoryId.HasValue)
        {
            resources = resources?.Where(r => r.CategoryId == categoryId.Value).ToList();
        }

        return View(resources);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Resource model)
    {
        if (!ModelState.IsValid) return View(model);

        _context.Resources.Add(model);
        await _context.SaveChangesAsync();

        // REGLA SENIOR: Invalidar inmediatamente la caché al modificar datos
        _cache.Remove(ResourceListCacheKey);

        TempData["SuccessMessage"] = "Recurso registrado exitosamente y catálogo actualizado.";
        return RedirectToAction(nameof(Index));
    }
}
```

---

## Paso 6: Verificación de la Prueba (Minutos 115 - 120)

1. Crear una reserva para un recurso de `10:00 AM` a `12:00 PM`.
2. Intentar crear inmediatamente otra reserva para el mismo recurso de `11:30 AM` a `01:00 PM` y comprobar que el sistema bloquea la creación por solapamiento.
3. Cancelar una reserva y verificar en SQL Server:
   - En `Bookings`, `IsDeleted` se actualizó a `1` (la fila sigue existiendo).
   - En la vista web, la reserva ya no aparece gracias al Global Query Filter.
   - En `AuditLogs`, se insertó una fila con los cambios serializados en JSON.
