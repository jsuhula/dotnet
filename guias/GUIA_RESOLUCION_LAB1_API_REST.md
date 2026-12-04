# Guía de Resolución: Laboratorio 1 - REST API Fintech & Wallet

Esta guía proporciona la arquitectura de referencia, snippets de código clave y el paso a paso cronológico para implementar el **Laboratorio 1** dentro de una prueba técnica de **2 horas**.

---

## ⏱️ Hoja de Ruta de Ejecución (Timebox: 120 Minutos)

```
[00-15m] Setup CLI & NuGet  ──>  [15-40m] Dominio & DbContext (Fluent API)
                                              │
[70-95m] Idempotencia & Endpoints <── [40-70m] Lógica Transferencia & Concurrencia
          │
[95-115m] Paginación & Statement  ──> [115-120m] Verificación & Pruebas
```

---

## Arquitectura del Proyecto: Separación en Capas (`API` y `LOGICA`)

La estructura recomendada para esta prueba técnica separa claramente la capa de transporte y presentación (`API`) de la capa de acceso a datos y lógica de negocio (`LOGICA`):

```
API.slnx (o .sln)
├── API/                 # Proyecto Web API (ASP.NET Core / .NET 10)
│   ├── Controllers/     # Endpoints HTTP (WalletsController, TransfersController)
│   ├── Filters/         # Filtros (IdempotencyFilter)
│   ├── Security/        # Helper de resolución de conexiones ofuscadas
│   ├── Program.cs       # DI, middleware y configuración del pipeline
│   └── appsettings.json # Configuraciones (con conexión protegida/ofuscada)
│
└── LOGICA/              # Proyecto Class Library (.NET 10)
    ├── Data/            # AppDbContext generado o configurado
    ├── Models/          # Entidades (Wallet, Transaction, LedgerEntry, IdempotencyKey, User)
    ├── DTOs/            # Modelos de transferencia de datos y resultados paginados
    ├── Services/        # Lógica transaccional (TransferService, StatementService)
    └── Security/        # CryptoHelper (Cifrado AES de cadenas de conexión)
```

---

## Paso 1: Creación del Proyecto y Paquetes NuGet (Minutos 0 - 15)

Ejecuta en la terminal dentro de `practica_dotnet/proyectos/`:

```powershell
# 1. Crear la solución y los dos proyectos (LOGICA y API)
mkdir API
cd API
dotnet new sln -n API
dotnet new classlib -n LOGICA
dotnet new webapi -n API --use-program-main=false
dotnet sln add LOGICA/LOGICA.csproj
dotnet sln add API/API.csproj

# 2. Agregar referencia: API depende de LOGICA
dotnet add API/API.csproj reference LOGICA/LOGICA.csproj

# 3. Instalar paquetes de EF Core en LOGICA
cd LOGICA
dotnet add package Microsoft.EntityFrameworkCore.SqlServer
dotnet add package Microsoft.EntityFrameworkCore.Tools

# 4. Instalar paquetes en API
cd ../API
dotnet add package Microsoft.EntityFrameworkCore.Design
dotnet add package FluentValidation.AspNetCore
dotnet add package Microsoft.AspNetCore.OpenApi

dotnet --list-sdks
dotnet new globaljson --sdk-version 8.0.34
# 5. Scaffold
dotnet tool uninstall --global dotnet-ef
dotnet tool install --global dotnet-ef --version 8.0.34
```

---

### 📦 Diccionario de Paquetes NuGet (¿Para qué sirve cada uno y dónde va?)

En una entrevista técnica senior, el evaluador observa si comprendes la diferencia entre paquetes de **tiempo de diseño (*Design-Time*)**, paquetes de **proveedor de datos (*Runtime Provider*)** y paquetes de **presentación/validación**:

| Paquete NuGet | ¿En qué proyecto va? | ¿Para qué sirve? (Justificación Técnica) |
|---|---|---|
| **`Microsoft.EntityFrameworkCore.SqlServer`** | `LOGICA` | Es el **proveedor oficial de base de datos** para SQL Server / Azure SQL. Traduce árboles de expresiones LINQ a consultas T-SQL nativas, gestiona conexiones, transacciones, parámetros SQL y tipos específicos de SQL Server (`ROWVERSION`, `DATETIME2`, etc.). |
| **`Microsoft.EntityFrameworkCore.Tools`** | `LOGICA` | Proporciona los comandos de consola de administración de paquetes (PowerShell / Package Manager Console en Visual Studio) como `Add-Migration`, `Update-Database`, `Scaffold-DbContext` y `Drop-Database`. |
| **`Microsoft.EntityFrameworkCore.Design`** | `API` | **Componente de Tiempo de Diseño (*Design-Time*)**. Es **OBLIGATORIO** en el proyecto de inicio (`API`) para que las herramientas de CLI (`dotnet ef`) puedan compilar e inspeccionar el ensamblado de arranque, descubrir el `DbContext`, leer la configuración de `Program.cs` y ejecutar migraciones o ingeniería inversa (*scaffold*). Se marca internamente con `PrivateAssets="all"` para no publicarse innecesariamente en producción. |
| **`Microsoft.EntityFrameworkCore`** | `LOGICA` *(Transitivo)* | Es el **núcleo agnóstico del ORM**. Contiene el `DbContext`, el motor de Change Tracking (rastreo de cambios), la infraestructura de Interceptores (`SaveChangesInterceptor`), y las APIs fluidas de modelado (`ModelBuilder`). Se instala automáticamente como dependencia de `SqlServer`. |
| **`FluentValidation.AspNetCore`** | `API` o `LOGICA` | Biblioteca para implementar **validaciones fuertemente tipadas y declarativas** (ej. validar que montos sean positivos, divisas válidas, UUIDs correctos) separando las reglas de validación de los modelos o DTOs (principio de responsabilidad única - SRP). |
| **`Microsoft.AspNetCore.OpenApi`** | `API` | Soporte nativo de .NET 8/9/10 para generar especificaciones OpenAPI / Swagger en tiempo de ejecución, permitiendo documentar y probar interactivamente los endpoints REST desde el navegador. |

---

## Paso 2: Protección y Ofuscación de la Cadena de Conexión

Para dar una excelente impresión en la prueba técnica y cumplir con el principio de *Security by Design*, **nunca dejes contraseñas en texto claro en `appsettings.json` ni en el código fuente**.

### Opción A (Estándar Oficial): .NET Secret Manager (`User Secrets`)
Las credenciales se guardan fuera del directorio del proyecto, en el perfil de usuario del sistema operativo (`%APPDATA%\Microsoft\UserSecrets\`):

```powershell
cd API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;MultipleActiveResultSets=true"
```
En `appsettings.json` solo dejas una plantilla genérica:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=WalletPaymentDb;Trusted_Connection=True;TrustServerCertificate=True;"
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
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("F1nt3ch_S3cur1ty_K3y_2026_N3t10!"); // 32 bytes (256 bits)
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

2. **En `API/appsettings.json`, guardar la cadena cifrada**:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "ENC:AQAAANCMnd8BFdERjHoAwE/Cl+sBAAAA..."
  }
}
```

3. **En `API/Program.cs`, resolverla transparentemente**:
```csharp
var rawConn = builder.Configuration.GetConnectionString("DefaultConnection")!;
var connectionString = rawConn.StartsWith("ENC:")
    ? LOGICA.Security.CryptoHelper.Decrypt(rawConn[4..])
    : rawConn;

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
```

---

## Paso 3: Generación del Modelo vía Database First (Scaffold) o Code First (Minutos 15 - 40)

Tienes dos alternativas de alto nivel para generar el modelo:

### Opción A (Recomendada): Database-First Scaffold con `dotnet ef`
Usa el comando oficial para generar las entidades y el `AppDbContext` en la carpeta `LOGICA`, evitando que se exponga la contraseña en `OnConfiguring`:

```powershell
# Ejecutado desde la raíz de la solución (donde está API.slnx):
dotnet ef dbcontext scaffold "Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;" Microsoft.EntityFrameworkCore.SqlServer `
  --project LOGICA `
  --startup-project API `
  --output-dir Models `
  --context-dir Data `
  --context AppDbContext `
  --no-onconfiguring `
  --force

# ONELINE
dotnet ef dbcontext scaffold "Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;" Microsoft.EntityFrameworkCore.SqlServer --project LOGICA --startup-project API --output-dir Models --context-dir Data --context AppDbContext --no-onconfiguring --force
```

> [!TIP]
> **Herramienta Visual (GUI)**:
> Puedes usar la extensión **EF Core Power Tools** en Visual Studio haciendo clic derecho sobre el proyecto `LOGICA` > *EF Core Power Tools* > *Reverse Engineer*. Te permite seleccionar visualmente las tablas con checkboxes, configurar si usar Fluent API y omitir cadenas hardcodeadas.

### Opción B: Modelado Manual con Fluent API (Code-First)
Si modelas manualmente las entidades en `LOGICA/Models/`:

### Entidad Billetera con Concurrencia Optimista
```csharp
namespace WalletApi.Domain;

public class Wallet
{
    public Guid Id { get; set; }
    public int UserId { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal Balance { get; set; }
    public bool IsLocked { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    
    // Token de concurrencia optimista para SQL Server
    public byte[] RowVersion { get; set; } = null!;
}
```

### Entidades de Transacción y Libro Mayor (Ledger)
```csharp
namespace WalletApi.Domain;

public class Transaction
{
    public long Id { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public Guid? SourceWalletId { get; set; }
    public Guid? DestinationWalletId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public string TransactionType { get; set; } = "TRANSFER";
    public string Status { get; set; } = "COMPLETED";
    public string? FailureReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class LedgerEntry
{
    public long Id { get; set; }
    public long TransactionId { get; set; }
    public Guid WalletId { get; set; }
    public string EntryType { get; set; } = "DEBIT"; // DEBIT o CREDIT
    public decimal Amount { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}

public class IdempotencyRecord
{
    public string Key { get; set; } = string.Empty;
    public string RequestPath { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
```

### ¿Dónde vive la configuración Fluent API? (Scaffold vs `IEntityTypeConfiguration<T>`)

Existen **dos formas** de organizar la configuración de tablas en Entity Framework Core. Es crucial entender esto para saber si debes crear ese archivo o si ya lo tienes:

#### Forma 1: Generada Automáticamente por Scaffold (¡Es lo que tú tienes ahora!)
Cuando ejecutaste `dotnet ef dbcontext scaffold`, EF Core colocó **toda la configuración junta** dentro del archivo `LOGICA/Data/AppDbContext.cs`, adentro del método `OnModelCreating`:

```csharp
// EN TU ARCHIVO ACTUAL: LOGICA/Data/AppDbContext.cs (Líneas 119-139)
modelBuilder.Entity<Wallet>(entity =>
{
    entity.HasKey(e => e.Id).IsClustered(false);
    entity.HasIndex(e => e.UserId, "CIX_Wallets_UserId").IsClustered();
    entity.Property(e => e.Balance).HasColumnType("decimal(18, 4)");
    entity.Property(e => e.RowVersion).IsRowVersion().IsConcurrencyToken();
    // ... ya está todo generado aquí por el comando de scaffold
});
```
> [!NOTE]
> **Si usaste Scaffold (Database-First)**: ¡**NO necesitas crear ningún archivo `WalletConfiguration.cs`**! El scaffold ya hizo todo el trabajo por ti dentro de `AppDbContext.cs`. Tu proyecto ya compila y funciona con esto.

---

#### Forma 2: Separada en Archivos Individuales con `IEntityTypeConfiguration<T>` (Buenas Prácticas Senior)

¿Por qué existe `IEntityTypeConfiguration<T>` y de dónde sale?
* **El Problema**: En proyectos de la vida real con 30 o 50 tablas, el método `OnModelCreating` de `AppDbContext.cs` se convierte en un archivo monstruo de 2,000 líneas ilegible y propenso a conflictos de Git.
* **La Solución Senior**: El patrón de configuración desacoplada (Principio de Responsabilidad Única - SRP). Se crea **un archivo `.cs` independiente por cada tabla**.

##### ¿Cómo lo creas manualmente paso a paso si deseas separar tu código?
1. Creas una carpeta llamada `Configurations` dentro de tu proyecto `LOGICA` (o `Infrastructure`):
   `LOGICA/Configurations/`
2. Creas un archivo C# llamado `WalletConfiguration.cs`.
3. Haces que implemente la interfaz `IEntityTypeConfiguration<Wallet>` que viene de `Microsoft.EntityFrameworkCore`:

```csharp
namespace LOGICA.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using LOGICA.Models;

// Esta clase contiene ÚNICAMENTE la configuración de la tabla Wallets
public class WalletConfiguration : IEntityTypeConfiguration<Wallet>
{
    public void Configure(EntityTypeBuilder<Wallet> builder)
    {
        builder.ToTable("Wallets");
        builder.HasKey(w => w.Id).IsClustered(false);
        builder.HasIndex(w => w.UserId, "CIX_Wallets_UserId").IsClustered();

        builder.Property(w => w.Balance)
               .HasPrecision(18, 4);

        // CLAVE SENIOR: Marcar RowVersion como Concurrency Token
        builder.Property(w => w.RowVersion)
               .IsRowVersion()
               .IsConcurrencyToken();
    }
}
```

4. **¿Cómo se conecta con `AppDbContext.cs`?**
   En lugar de tener 500 líneas en `OnModelCreating`, reemplazas todo con **una sola línea**:
   ```csharp
   protected override void OnModelCreating(ModelBuilder modelBuilder)
   {
       base.OnModelCreating(modelBuilder);

       // Busca automáticamente TODAS las clases que implementen IEntityTypeConfiguration en este proyecto
       modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
   }
   ```
   *EF Core por reflexión registrará `WalletConfiguration`, `TransactionConfiguration`, etc., automáticamente sin ensuciar el `DbContext`.*

> [!TIP]
> **¿Cómo hacerlo automáticamente con la herramienta visual?**
> En **EF Core Power Tools**, en la pantalla de opciones del *Reverse Engineer*, marca la casilla **"Split DbContext into IEntityTypeConfiguration<T> classes"**. La herramienta te creará la carpeta y los archivos individuales automáticamente en lugar de ponerlo todo en `AppDbContext.cs`.

En el `WalletDbContext`:
```csharp
public class WalletDbContext : DbContext
{
    public WalletDbContext(DbContextOptions<WalletDbContext> options) : base(options) { }

    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WalletDbContext).Assembly);
        
        modelBuilder.Entity<IdempotencyRecord>(b =>
        {
            b.ToTable("IdempotencyKeys");
            b.HasKey(x => x.Key);
        });
    }
}
```

---

## Paso 3: Core Transaccional con Concurrencia y Resiliencia (Minutos 40 - 70)

Crea un servicio transaccional `TransferService.cs`:

```csharp
public interface ITransferService
{
    Task<TransferResultDto> ExecuteTransferAsync(TransferRequestDto request, CancellationToken ct);
}

public class TransferService : ITransferService
{
    private readonly WalletDbContext _context;
    private readonly ILogger<TransferService> _logger;

    public TransferService(WalletDbContext context, ILogger<TransferService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<TransferResultDto> ExecuteTransferAsync(TransferRequestDto request, CancellationToken ct)
    {
        // 1. Usar ExecutionStrategy para soportar reintentos en SQL Server con transacciones manuales
        var strategy = _context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(ct);

            try
            {
                // 2. Cargar billetera origen y destino
                var sourceWallet = await _context.Wallets
                    .FirstOrDefaultAsync(w => w.Id == request.SourceWalletId, ct)
                    ?? throw new KeyNotFoundException("Billetera origen no encontrada.");

                var destWallet = await _context.Wallets
                    .FirstOrDefaultAsync(w => w.Id == request.DestinationWalletId, ct)
                    ?? throw new KeyNotFoundException("Billetera destino no encontrada.");

                // Validaciones de negocio
                if (sourceWallet.IsLocked || destWallet.IsLocked)
                    throw new InvalidOperationException("Una de las billeteras se encuentra bloqueada.");

                if (sourceWallet.Balance < request.Amount)
                    throw new InvalidOperationException("Saldo insuficiente en la billetera origen.");

                if (sourceWallet.Currency != destWallet.Currency)
                    throw new InvalidOperationException("Las billeteras no comparten la misma divisa.");

                // 3. Aplicar Débito y Crédito
                sourceWallet.Balance -= request.Amount;
                sourceWallet.UpdatedAtUtc = DateTime.UtcNow;

                destWallet.Balance += request.Amount;
                destWallet.UpdatedAtUtc = DateTime.UtcNow;

                // 4. Crear Cabecera de Transacción
                var txReference = $"TX-{Guid.NewGuid():N}"[..18].ToUpper();
                var tx = new Transaction
                {
                    TransactionReference = txReference,
                    SourceWalletId = sourceWallet.Id,
                    DestinationWalletId = destWallet.Id,
                    Amount = request.Amount,
                    Currency = sourceWallet.Currency,
                    TransactionType = "TRANSFER",
                    Status = "COMPLETED",
                    CreatedAtUtc = DateTime.UtcNow
                };
                _context.Transactions.Add(tx);
                await _context.SaveChangesAsync(ct); // Genera el ID de transacción

                // 5. Crear Asientos de Partida Doble en Libro Mayor
                var debitEntry = new LedgerEntry
                {
                    TransactionId = tx.Id,
                    WalletId = sourceWallet.Id,
                    EntryType = "DEBIT",
                    Amount = request.Amount,
                    BalanceAfter = sourceWallet.Balance,
                    Description = $"Transferencia enviada a {destWallet.Id}: {request.Description}",
                    CreatedAtUtc = DateTime.UtcNow
                };

                var creditEntry = new LedgerEntry
                {
                    TransactionId = tx.Id,
                    WalletId = destWallet.Id,
                    EntryType = "CREDIT",
                    Amount = request.Amount,
                    BalanceAfter = destWallet.Balance,
                    Description = $"Transferencia recibida de {sourceWallet.Id}: {request.Description}",
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.LedgerEntries.AddRange(debitEntry, creditEntry);

                // 6. Persistir cambios finales y confirmar transacción
                await _context.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                return new TransferResultDto(tx.Id, txReference, sourceWallet.Balance, destWallet.Balance, "COMPLETED");
            }
            catch (DbUpdateConcurrencyException ex)
            {
                await transaction.RollbackAsync(ct);
                _logger.LogWarning(ex, "Conflicto de concurrencia detectado en la transferencia.");
                throw; // El middleware capturará y retornará HTTP 409 Conflict
            }
            catch (Exception)
            {
                await transaction.RollbackAsync(ct);
                throw;
            }
        });
    }
}
```

---

## Paso 4: Idempotencia y Endpoint de Transferencia (Minutos 70 - 95)

Implementa un servicio o filtro de Idempotencia:

```csharp
public class IdempotencyFilter : IEndpointFilter
{
    private readonly WalletDbContext _context;
    public IdempotencyFilter(WalletDbContext context) => _context = context;

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!http.Request.Headers.TryGetValue("Idempotency-Key", out var keyValues))
            return Results.BadRequest(new ProblemDetails { Detail = "El encabezado Idempotency-Key es obligatorio." });

        var key = keyValues.ToString();
        var existing = await _context.IdempotencyRecords.FindAsync(key);
        if (existing != null && existing.ExpiresAtUtc > DateTime.UtcNow)
        {
            // Retornar respuesta previa almacenada sin volver a procesar
            http.Response.StatusCode = existing.StatusCode;
            return Results.Content(existing.ResponseBody, "application/json");
        }

        var result = await next(context);

        // Guardar resultado exitoso para futuros reintentos
        if (result is IStatusCodeHttpResult { StatusCode: 200 or 201 } statusResult)
        {
            var bodyJson = JsonSerializer.Serialize(result);
            _context.IdempotencyRecords.Add(new IdempotencyRecord
            {
                Key = key,
                RequestPath = http.Request.Path,
                RequestHash = string.Empty,
                StatusCode = statusResult.StatusCode ?? 200,
                ResponseBody = bodyJson,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = DateTime.UtcNow.AddHours(1)
            });
            await _context.SaveChangesAsync();
        }

        return result;
    }
}
```

---

## Paso 5: Consulta Paginada de Alto Rendimiento (Minutos 95 - 115)

```csharp
app.MapGet("/api/v1/wallets/{id:guid}/statement", async (
    Guid id,
    int pageNumber,
    int pageSize,
    DateTime? fromDate,
    DateTime? toDate,
    WalletDbContext context,
    CancellationToken ct) =>
{
    pageNumber = pageNumber < 1 ? 1 : pageNumber;
    pageSize = pageSize is < 1 or > 100 ? 10 : pageSize;

    var query = context.LedgerEntries
        .AsNoTracking() // 100% Sin rastreo en memoria
        .Where(x => x.WalletId == id);

    if (fromDate.HasValue) query = query.Where(x => x.CreatedAtUtc >= fromDate.Value);
    if (toDate.HasValue) query = query.Where(x => x.CreatedAtUtc <= toDate.Value);

    var totalRecords = await query.CountAsync(ct);

    // Proyección directa con paginación a nivel de SQL Server (OFFSET-FETCH)
    var items = await query
        .OrderByDescending(x => x.CreatedAtUtc)
        .Skip((pageNumber - 1) * pageSize)
        .Take(pageSize)
        .Select(x => new StatementEntryDto(
            x.Id,
            x.TransactionId,
            x.EntryType,
            x.Amount,
            x.BalanceAfter,
            x.Description,
            x.CreatedAtUtc
        ))
        .ToListAsync(ct);

    var totalPages = (int)Math.Ceiling((double)totalRecords / pageSize);

    return Results.Ok(new PagedResult<StatementEntryDto>(
        items,
        totalRecords,
        pageNumber,
        totalPages,
        pageNumber < totalPages,
        pageNumber > 1
    ));
});
```

---

## Paso 6: Verificación de la Prueba (Minutos 115 - 120)

1. Ejecutar `dotnet run` y abrir Swagger (`/swagger`).
2. Probar transferencias normales y luego probar dos solicitudes concurrentes con el mismo `Idempotency-Key` para comprobar que la segunda devuelve la misma respuesta sin debitar saldo dos veces.
3. Verificar en SQL Server:
   ```sql
   SELECT * FROM dbo.Wallets;
   SELECT * FROM dbo.Transactions ORDER BY CreatedAtUtc DESC;
   SELECT * FROM dbo.LedgerEntries ORDER BY CreatedAtUtc DESC;
   ```
