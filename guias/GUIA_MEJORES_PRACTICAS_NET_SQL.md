# Guía Maestra de Mejores Prácticas: .NET 8/9, Entity Framework Core y SQL Server
**Nivel: Senior Developer / Software Architect**

---

## 1. Fundamentos de Arquitectura en .NET

### 1.1. Inyección de Dependencias (DI) y Ciclos de Vida
El contenedor nativo de .NET (`Microsoft.Extensions.DependencyInjection`) maneja tres ciclos de vida:
- **`Transient`**: Instancia nueva por cada solicitud. Usar para servicios ligeros sin estado (ej. validadores FluentValidation, mapeadores puros).
- **`Scoped`**: Instancia única dentro del alcance de una solicitud HTTP o un `IServiceScope`. **El `DbContext` de EF Core es siempre Scoped**.
- **`Singleton`**: Instancia única para toda la vida del proceso. Usar para memorias caché en memoria (`IMemoryCache`), clientes HTTP reutilizados (`HttpClient` vía `IHttpClientFactory`), o configuraciones inmutables (`IOptions<T>`).

> [!CAUTION]
> **Anti-Patrón "Captive Dependency" (Dependencia Cautiva)**:
> Inyectar un servicio `Scoped` (como `DbContext`) directamente en el constructor de un `Singleton` (como un `BackgroundService` o Worker).
> **Efecto catastrófico**: El `DbContext` vivirá para siempre, su Change Tracker crecerá sin límite causando fuga de memoria (*Memory Leak*) y consultas desactualizadas.
> **Solución Senior**: Inyectar `IServiceScopeFactory` en el Worker y abrir un scope manual:
> ```csharp
> public class ProcessQueueWorker : BackgroundService
> {
>     private readonly IServiceScopeFactory _scopeFactory;
>     public ProcessQueueWorker(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;
> 
>     protected override async Task ExecuteAsync(CancellationToken stoppingToken)
>     {
>         while (!stoppingToken.IsCancellationRequested)
>         {
>             using var scope = _scopeFactory.CreateScope();
>             var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
>             await dbContext.DoWorkAsync(stoppingToken);
>             await Task.Delay(5000, stoppingToken);
>         }
>     }
> }
> ```

### 1.2. Manejo Centralizado de Excepciones (RFC 7807 ProblemDetails)
En .NET 8/9 se debe utilizar la interfaz nativa `IExceptionHandler`:

```csharp
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;
    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Excepción no controlada: {Message}", exception.Message);

        var (statusCode, title, detail) = exception switch
        {
            ValidationException vex => (StatusCodes.Status400BadRequest, "Validación Fallida", vex.Message),
            KeyNotFoundException notFound => (StatusCodes.Status404NotFound, "Recurso no encontrado", notFound.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflicto de Concurrencia", "El registro fue modificado por otro proceso."),
            _ => (StatusCodes.Status500InternalServerError, "Error Interno del Servidor", "Ocurrió un error inesperado.")
        };

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
```

---

## 2. Entity Framework Core: Prácticas de Alto Rendimiento

### 2.1. Tracking vs No-Tracking
- **`AsNoTracking()`**: Debe ser la regla por defecto en **todas** las consultas de lectura (GET).
  - *¿Por qué?* EF Core no registrará las entidades en el `ChangeTracker`. Esto reduce drásticamente el consumo de memoria en el heap y mejora los tiempos de serialización en un 40-70%.
- **`AsTracking()`**: Usar **únicamente** cuando se planea modificar o eliminar la entidad consultada dentro del mismo contexto:
  ```csharp
  // LECTURA (100% AsNoTracking)
  var items = await _context.Products
      .AsNoTracking()
      .Where(p => p.IsActive)
      .Select(p => new ProductDto(p.Id, p.Name, p.Price))
      .ToListAsync(cancellationToken);
  ```

### 2.2. Proyecciones Select y Prevención del Problema N+1
- **Nunca devolver la entidad de dominio completa hacia el frontend o API**:
  - Traer solo los campos necesarios con `.Select()` genera un `SELECT col1, col2 FROM ...` en SQL en lugar de `SELECT *`.
  - Las relaciones hijas proyectadas dentro de un `.Select()` se resuelven en un solo `JOIN` en SQL, evitando por completo el infame problema **N+1**:
  ```csharp
  // ÓPTIMO: Se genera un único JOIN en SQL con solo las 3 columnas necesarias
  var orders = await _context.Orders
      .AsNoTracking()
      .Where(o => o.CustomerId == customerId)
      .Select(o => new OrderSummaryDto(
          o.Id,
          o.OrderDate,
          o.Lines.Select(l => l.ProductName).ToList()
      ))
      .ToListAsync(cancellationToken);
  ```

### 2.3. Split Queries (`AsSplitQuery()`) vs Single Query
Al hacer `.Include()` sobre múltiples colecciones hijas 1:N, una sola consulta SQL produce un **producto cartesiano masivo** (duplicando filas de la entidad padre por cada hijo y nieto).
- **Regla Senior**: Si se cargan 2 o más colecciones hijas, usar `.AsSplitQuery()`:
  ```csharp
  var userWithData = await _context.Users
      .Include(u => u.Wallets)
      .Include(u => u.RoleClaims)
      .AsSplitQuery() // Ejecuta 3 SELECTs independientes en SQL en lugar de un producto cartesiano pesado
      .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
  ```

### 2.4. Control de Concurrencia Optimista con RowVersion
Para evitar que dos usuarios sobreescriban los datos del otro sin saberlo (*Lost Update Problem*):
1. **En SQL Server**: Columna de tipo `ROWVERSION` (equivalente a `byte[]` de 8 bytes que SQL Server incrementa automáticamente en cada UPDATE).
2. **En EF Core (Fluent API)**:
   ```csharp
   builder.Property(w => w.RowVersion)
          .IsRowVersion(); // Configura la columna como token de concurrencia optimista
   ```
3. **Manejo en Código**:
   ```csharp
   try
   {
       await _context.SaveChangesAsync(cancellationToken);
   }
   catch (DbUpdateConcurrencyException ex)
   {
       // Manejo senior: recargar valores o rechazar con 409 Conflict
       throw new ConcurrencyConflictException("El registro fue modificado por otra transacción.");
   }
   ```

### 2.5. Organización de Fluent API: OnModelCreating vs IEntityTypeConfiguration<T>
- **Todo en `OnModelCreating`**: Es lo que genera por defecto `dotnet ef dbcontext scaffold`. Para pocas tablas (2-5) es funcional y directo.
- **Separado con `IEntityTypeConfiguration<T>`**: Para proyectos medianos/grandes, evita el anti-patrón de un `DbContext` de 3,000 líneas. Se crea una clase por entidad (ej. `WalletConfiguration : IEntityTypeConfiguration<Wallet>`) y se registra automáticamente con:
  ```csharp
  modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
  ```

### 2.6. Interceptores de EF Core (`SaveChangesInterceptor`)
Permite centralizar auditoría, soft-delete o métricas sin contaminar controladores o servicios:
```csharp
public class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUserProvider _userProvider;
    public AuditSaveChangesInterceptor(ICurrentUserProvider userProvider) => _userProvider = userProvider;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context == null) return base.SavingChangesAsync(eventData, result, cancellationToken);

        var userId = _userProvider.GetCurrentUser();
        var now = DateTime.UtcNow;

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.CreatedBy = userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.LastModifiedAtUtc = now;
                entry.Entity.LastModifiedBy = userId;
            }
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
```

### 2.6. Resiliencia de Conexión y Execution Strategy
Las caídas transitorias de red en entornos Cloud o bases de datos compartidas son normales. Se debe configurar reintento automático:
```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(15),
            errorNumbersToAdd: null);
    }));
```
> [!IMPORTANT]
> Si abres una transacción manual (`BeginTransactionAsync()`), el `EnableRetryOnFailure` fallará a menos que la envuelvas dentro de la estrategia de ejecución:
> ```csharp
> var strategy = _context.Database.CreateExecutionStrategy();
> await strategy.ExecuteAsync(async () =>
> {
>     using var transaction = await _context.Database.BeginTransactionAsync();
>     // Operaciones atómicas
>     await _context.SaveChangesAsync();
>     await transaction.CommitAsync();
> });
> ```

---

## 3. SQL Server: Prácticas de Ingeniería y Base de Datos Senior

### 3.1. Read Committed Snapshot Isolation (RCSI)
Por defecto, SQL Server usa bloqueos compartidos (*Shared Locks - S*) para lecturas en `READ COMMITTED`. Esto significa que **un SELECT bloquea los UPDATEs y un UPDATE bloquea los SELECTs**, causando bloqueos en cascada y *Deadlocks*.

**La solución de todo arquitecto Senior**:
```sql
ALTER DATABASE MiBaseDeDatos SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
```
Con RCSI, las lecturas consultan la versión anterior de la fila en `tempdb` sin adquirir bloqueos compartidos. **Lectores y escritores nunca se bloquean mutuamente**.

### 3.2. Clustered Index: Claves Secuenciales vs GUID Aleatorio
- **`UNIQUEIDENTIFIER` con `NEWID()` (GUID Aleatorio)**: Causa fragmentación masiva de páginas de índice (*Page Splits*). Cada inserción rompe páginas en disco y degrada la velocidad en millones de registros.
- **Práctica Senior**:
  - Usar claves numéricas secuenciales (`BIGINT IDENTITY(1,1)`).
  - Si el negocio requiere GUIDs, usar `NEWSEQUENTIALID()` en SQL Server o el estándar `Ulid` / `UuidV7` en .NET.

### 3.3. Índices Cubrientes (Covering Indexes con INCLUDE)
Cuando una consulta busca por una columna y lee 2 columnas adicionales:
```sql
-- Si el índice solo incluye WalletId, SQL Server debe hacer un "Key Lookup" costoso a la tabla Clustered
-- SOLUCIÓN SENIOR: Covering Index
CREATE NONCLUSTERED INDEX IX_LedgerEntries_Wallet
ON dbo.LedgerEntries(WalletId, CreatedAtUtc DESC)
INCLUDE (EntryType, Amount, BalanceAfter);
```
SQL Server responde la consulta al 100% desde las hojas del índice secundario sin tocar la tabla principal.

### 3.4. Índices Filtrados (Filtered Indexes)
Para tablas con borrado lógico (`IsDeleted`) o estados:
```sql
CREATE NONCLUSTERED INDEX IXF_Active_Resources
ON dbo.Resources(CategoryId)
INCLUDE (Name, Code)
WHERE IsDeleted = 0;
```
El índice pesa un 90% menos y acelera las consultas de registros activos.

### 3.5. Tipos de Datos Correctos
| Necesidad de Negocio | Tipo Prohibido | Tipo Recomendado Senior | Razón Técnica |
|---|---|---|---|
| Dinero / Saldos | `FLOAT`, `DOUBLE`, `MONEY` | `DECIMAL(18,4)` | Evita errores de redondeo de punto flotante binario y problemas de precisión en 4 decimales. |
| Fechas y Tiempos | `DATETIME` | `DATETIME2(7)` | `DATETIME` tiene precisión de 3.33ms y rango limitado. `DATETIME2` es estándar ANSI y ahorra bytes. Guardar siempre en UTC. |
| Textos Cortos fijos | `NVARCHAR(MAX)` | `VARCHAR(X)` o `NVARCHAR(X)` | `NVARCHAR(MAX)` no puede indexarse eficientemente y almacena datos fuera de la página. |

---

## 4. Patrones de Diseño Recomendados para Pruebas Técnicas

1. **Clean Architecture / Vertical Slices / Capas Separadas**: Separar al menos la capa de transporte (`API`) de la capa de datos/negocio (`LOGICA`). Es limpio, mantenible y rápido de estructurar.
2. **Idempotency Pattern**: Almacenar el hash de la petición y su respuesta para evitar duplicaciones en reintentos.
3. **Optimistic Locking**: Detectar `DbUpdateConcurrencyException` y mapear a `409 Conflict`.
4. **Protección de Cadenas de Conexión (Security by Design)**:
   - **Nunca** dejar contraseñas en texto plano dentro de `appsettings.json` o `OnConfiguring`.
   - Utilizar `.NET Secret Manager` (`dotnet user-secrets`) para desarrollo local sin contaminar Git.
   - Ofuscar o cifrar la cadena con AES / DPAPI si se desea proteger la configuración en repositorios de prueba.


## Scaffolding de Código y Plantillas
- dotnet ef dbcontext scaffold "Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;" Microsoft.EntityFrameworkCore.SqlServer --output-dir Models --context-dir Data --context AppDbContext --project LOGICA\LOGICA.csproj --startup-project API/API.csproj