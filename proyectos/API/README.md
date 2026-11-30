# Proyecto Lab 1: API REST Fintech (Billetera Virtual & Transacciones)
**Arquitectura en 2 Capas: `API` (Presentación) + `LOGICA` (Dominio, Datos y Negocio)**

Este documento contiene la validación de tu progreso, las mejores prácticas para **Database-First Scaffolding**, y las estrategias para **proteger y ofuscar la cadena de conexión** en una prueba técnica Senior.

---

## 🏛️ Estructura de la Solución (1 Archivo por Clase - Senior Clean Architecture)

```
API.slnx
├── API/                                  # Proyecto Web API (Presentación)
│   ├── Controllers/
│   │   ├── WalletsController.cs         # Endpoints de consulta, saldo y depósito
│   │   ├── TransfersController.cs       # Endpoint de transferencias con Idempotencia
│   │   └── HealthController.cs          # Health check activo contra SQL Server
│   ├── Middleware/
│   │   └── ExceptionHandlingMiddleware.cs # RFC 7807 ProblemDetails centralizado
│   ├── Properties/
│   │   └── launchSettings.json          # Puertos HTTP 5294 / HTTPS 7060 con Scalar
│   ├── Program.cs                       # Pipeline HTTP, Scalar y DI
│   └── appsettings.json                 # Configuración limpia (sin contraseñas)
│
└── LOGICA/                               # Biblioteca de Clases (Dominio, Datos y Negocio)
    ├── Data/
    │   └── AppDbContext.cs              # DbContext con RowVersion y collation UTF8
    ├── Models/                          # Entidades individuales (1 clase por archivo)
    │   ├── Wallet.cs
    │   ├── Transaction.cs
    │   ├── LedgerEntry.cs
    │   ├── IdempotencyKey.cs
    │   └── User.cs
    ├── DTOs/                            # DTOs modulares por característica
    │   ├── Common/
    │   │   └── PagedResult.cs
    │   ├── Wallets/
    │   │   └── WalletSummaryDto.cs
    │   ├── Deposits/
    │   │   ├── DepositRequestDto.cs
    │   │   └── DepositResponseDto.cs
    │   ├── Transfers/
    │   │   ├── TransferRequestDto.cs
    │   │   └── TransferResponseDto.cs
    │   └── Statements/
    │       ├── StatementQueryDto.cs
    │       └── StatementItemDto.cs
    ├── Validators/                      # Validadores individuales FluentValidation
    │   ├── DepositRequestValidator.cs
    │   └── TransferRequestValidator.cs
    ├── Services/                        # Lógica transaccional
    │   ├── WalletService.cs
    │   └── TransferService.cs
    └── Security/
        └── CryptoHelper.cs
```

---

## 1. Diagnóstico y Validación de tu Progreso Actual

Tu solución ha sido analizada y compilada exitosamente con `dotnet build` (**0 Errores, 0 Advertencias**).

### ✅ Lo que has hecho de forma sobresaliente:
1. **Separación de Responsabilidades**: Crear el proyecto de biblioteca de clases `LOGICA` y el proyecto web `API` con su referencia de proyecto configurada (`<ProjectReference Include="..\LOGICA\LOGICA.csproj" />`).
2. **Scaffold Exitoso de la Base de Datos**: Has ejecutado la ingeniería inversa (*reverse engineering*) generando correctamente:
   - `LOGICA/Data/AppDbContext.cs`
   - `LOGICA/Models/` (`Wallet`, `User`, `Transaction`, `LedgerEntry`, `IdempotencyKey`).
3. **Reconocimiento de Concurrencia**: EF Core mapeó automáticamente la columna `RowVersion` con `.IsRowVersion().IsConcurrencyToken()`, lo cual es indispensable para el manejo de concurrencia optimista requerido en el laboratorio.

### ⚠️ Puntos críticos que debes corregir de inmediato:
1. **Credenciales en Texto Plano en `AppDbContext.cs`**:
   - En `LOGICA/Data/AppDbContext.cs` (líneas 29-31), el scaffold colocó la cadena con usuario `sa` y contraseña `"Desarrollo."` directamente en el método `OnConfiguring`.
   - **Impacto en prueba técnica**: Un evaluador Senior penaliza esto inmediatamente. Debe eliminarse o comentarse ese método y suministrar la conexión desde `Program.cs` en el proyecto `API`.
2. **Typo en `appsettings.json`**:
   - En `API/appsettings.json`, la clave se guardó como `"DefaultConnections"` (con 's' al final). La convención estándar de ASP.NET Core es `"DefaultConnection"`.
3. **Falta el Registro en DI (`Program.cs`)**:
   - `AppDbContext` aún no está registrado en el contenedor de servicios de `API/Program.cs` mediante `builder.Services.AddDbContext<AppDbContext>(...)`.

---

## 2. 📦 Diccionario de Paquetes NuGet (¿Para qué sirve cada uno y dónde va?)

En una entrevista técnica senior, debes poder justificar con precisión técnica la razón de ser de cada paquete en tu solución:

| Paquete NuGet | Proyecto donde reside | Propósito Técnico y Justificación |
|---|---|---|
| **`Microsoft.EntityFrameworkCore.SqlServer`** | `LOGICA` | **Proveedor de Datos Oficial**. Permite que EF Core interactúe con Microsoft SQL Server y Azure SQL Database. Traduce expresiones LINQ a dialecto T-SQL optimizado, administra el pool de conexiones, mapea tipos nativos de SQL Server (`ROWVERSION`, `DATETIME2`, `DECIMAL(18,4)`) y gestiona transacciones y puntos de guardado (*savepoints*). |
| **`Microsoft.EntityFrameworkCore.Tools`** | `LOGICA` | **Herramientas de Consola de Visual Studio / PowerShell**. Habilita los comandos en la Consola del Administrador de Paquetes (`Add-Migration`, `Update-Database`, `Scaffold-DbContext`). |
| **`Microsoft.EntityFrameworkCore.Design`** | `API` | **Componente de Tiempo de Diseño (*Design-Time*)**. Es **OBLIGATORIO** en el proyecto ejecutable (`API`) para que las herramientas de CLI (`dotnet ef`) puedan compilar e inspeccionar el ensamblado de inicio, descubrir el `DbContext`, leer la configuración de `Program.cs` y ejecutar migraciones o ingeniería inversa (*scaffold*). Se marca internamente con `PrivateAssets="all"`. |
| **`Microsoft.EntityFrameworkCore`** | `LOGICA` *(Transitivo)* | **Motor Núcleo del ORM**. Contiene las abstracciones centrales: `DbContext`, `DbSet<T>`, el motor de seguimiento de cambios (*Change Tracker*), y la infraestructura de Interceptores (`SaveChangesInterceptor`). Viene incluido automáticamente con `SqlServer`. |
| **`FluentValidation.AspNetCore`** | `API` o `LOGICA` | **Validación Declarativa y Fuertemente Tipada**. Desacopla las reglas de validación de las clases DTO o ViewModels (principio SRP), permitiendo validar montos positivos, divisas válidas, UUIDs correctos y reglas complejas antes de tocar la base de datos. |
| **`Microsoft.AspNetCore.OpenApi`** | `API` | **Documentación Interactiva**. Soporte nativo de ASP.NET Core para generar especificaciones OpenAPI (Swagger) en tiempo de ejecución, permitiendo probar y documentar los endpoints REST de forma visual. |
| **`Microsoft.Extensions.Caching.Memory`** | `API` o `LOGICA` | **Caché en Memoria RAM**. Implementación de `IMemoryCache` para almacenar objetos de consulta frecuente en la memoria del servidor con expiraciones relativas, deslizantes e invalidación bajo demanda. |

---

## 3. Guía Database-First con Scaffold (CLI y Herramientas Visuales)

### 2.1. Comando CLI Oficial de `dotnet ef` (Recomendado)

Para ejecutar el scaffold de la base de datos de manera limpia y sin hardcodear contraseñas en el código fuente:

```powershell
# 1. Asegúrate de tener la herramienta global de EF instalada
dotnet tool install --global dotnet-ef
# Si ya la tienes, actualízala:
dotnet tool update --global dotnet-ef

# 2. Situado en la carpeta raíz de la solución (donde está API.slnx):
dotnet ef dbcontext scaffold "Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;" Microsoft.EntityFrameworkCore.SqlServer `
  --project LOGICA `
  --startup-project API `
  --output-dir Models `
  --context-dir Data `
  --context AppDbContext `
  --no-onconfiguring `
  --force
```

#### Explicación de los parámetros clave (Perfil Senior):
- `--project LOGICA`: Indica que las entidades y el `DbContext` se generarán en la capa de lógica.
- `--startup-project API`: Proyecto que contiene la configuración y dependencias de arranque.
- `--no-onconfiguring`: **MUY IMPORTANTE**. Evita que EF Core genere el método `OnConfiguring` con la cadena de conexión hardcodeada en el archivo `AppDbContext.cs`.
- `--force`: Permite regenerar los modelos si realizas cambios en el script SQL sin tener que borrar los archivos manualmente.

> [!TIP]
> **Scaffold leyendo desde `appsettings.json` o Secretos**:
> En lugar de escribir la cadena en la consola, puedes usar:
> ```powershell
> dotnet ef dbcontext scaffold "Name=ConnectionStrings:DefaultConnection" Microsoft.EntityFrameworkCore.SqlServer --project LOGICA --startup-project API --output-dir Models --context-dir Data --context AppDbContext --no-onconfiguring --force
> ```

---

### 2.2. Herramientas Visuales (GUI)

Si prefieres una interfaz gráfica para hacer el scaffold con checkboxes y vistas previas:

1. **EF Core Power Tools (Visual Studio)**:
   - Es la herramienta visual más popular y respetada en .NET (creada por Erik Ejlskov Jensen, MVP de Microsoft).
   - **Instalación**: Desde Visual Studio en *Extensiones* > *Administrar Extensiones* > Buscar **EF Core Power Tools**.
   - **Uso**: Clic derecho sobre el proyecto `LOGICA` > *EF Core Power Tools* > *Reverse Engineer*.
   - Te permite seleccionar la conexión a SQL Server, marcar con checkboxes las tablas que deseas incluir, renombrar clases y configurar si deseas Fluent API o Data Annotations de forma 100% visual.

2. **Entity Framework Core UI / GUI (VS Code)**:
   - Si trabajas en Visual Studio Code, instala la extensión **"vscode-database-client"** o **"EF Core UI"** para ejecutar migraciones y scaffolds desde una interfaz lateral.

---

### 🔍 ¿Qué es `IEntityTypeConfiguration<T>` y por qué en tu solución no existe ese archivo?

Es muy común preguntarse: *¿De dónde salió ese archivo `WalletConfiguration.cs` y por qué no lo veo en mi proyecto?*

#### 1. En tu proyecto actual (Scaffold Database-First):
Cuando ejecutaste el comando `dotnet ef dbcontext scaffold`, EF Core generó **toda la configuración junta** adentro del método `OnModelCreating` en el archivo `LOGICA/Data/AppDbContext.cs` (líneas 119 a 139):
```csharp
// EN TU CÓDIGO ACTUAL: LOGICA/Data/AppDbContext.cs
modelBuilder.Entity<Wallet>(entity =>
{
    entity.HasKey(e => e.Id).IsClustered(false);
    entity.HasIndex(e => e.UserId, "CIX_Wallets_UserId").IsClustered();
    entity.Property(e => e.Balance).HasColumnType("decimal(18, 4)");
    entity.Property(e => e.RowVersion).IsRowVersion().IsConcurrencyToken();
    // ...
});
```
**Conclusión**: ¡**Tu solución ya tiene la configuración completa**! No necesitas crear ningún archivo `WalletConfiguration.cs` para que tu API funcione.

#### 2. ¿Para qué sirve y cuándo se usa `IEntityTypeConfiguration<T>`?
En proyectos grandes con 30 a 50 tablas, tener todo dentro de `AppDbContext.cs` crea un archivo gigante de más de 2,000 líneas ("God Object").
Para resolver esto, los desarrolladores Senior separan la configuración de cada tabla en su propio archivo:
* **¿Cómo se crea?**:
  1. Creas una carpeta `LOGICA/Configurations/`.
  2. Creas la clase `WalletConfiguration.cs` que implemente la interfaz `IEntityTypeConfiguration<Wallet>` de EF Core.
  3. Mueves allí el bloque de código de configuración de la tabla.
* **¿Cómo se activa en el DbContext?**:
  En `AppDbContext.cs`, dentro de `OnModelCreating`, simplemente agregas:
  ```csharp
  modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
  ```
  Esta línea escanea automáticamente el proyecto y registra todas las clases de configuración individuales sin tener que escribirlas a mano.

> [!TIP]
> Si usas **EF Core Power Tools**, puedes marcar la casilla *"Split DbContext into IEntityTypeConfiguration<T> classes"* y la herramienta te creará los archivos separados automáticamente en lugar de ponerlo todo en `AppDbContext.cs`.

---

## 4. Protección y Ofuscación de la Cadena de Conexión

Para impresionar a un evaluador técnico y demostrar mentalidad de seguridad (*Security by Design*), **nunca dejes contraseñas en texto claro en `appsettings.json` ni en el repositorio**.

Aquí tienes las dos mejores alternativas aplicables a tu proyecto:

---

### Opción A: .NET Secret Manager (`User Secrets`) — Estándar Oficial de la Industria

Es el mecanismo nativo de .NET para desarrollo local. Guarda las credenciales en un archivo JSON en tu perfil de usuario de Windows (`%APPDATA%\Microsoft\UserSecrets\<Id>\secrets.json`), **fuera del repositorio Git**.

#### Paso 1: Inicializar y guardar la conexión
Ejecuta desde la carpeta del proyecto `API`:
```powershell
cd API
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;MultipleActiveResultSets=true"
```

#### Paso 2: Tu `appsettings.json` queda completamente limpio
```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=WalletPaymentDb;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```
En tiempo de ejecución local, .NET automáticamente sobreescribe el valor de `appsettings.json` con el de tus `User Secrets`.

---

### Opción B: Ofuscación / Cifrado Simétrico (AES-256) con Helper de Configuración

Si quieres dar un paso extra y mostrar al evaluador cómo ofuscar/cifrar la cadena en el propio `appsettings.json`, crea un helper de cifrado simétrico en `LOGICA`.

#### 1. Crear el Helper en `LOGICA/Security/CryptoHelper.cs`:
```csharp
using System.Security.Cryptography;
using System.Text;

namespace LOGICA.Security;

public static class CryptoHelper
{
    // Clave simétrica de 256 bits (32 bytes) para propósitos de ofuscación de prueba técnica
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("F1nt3ch_S3cur1ty_K3y_2026_N3t10!");
    private static readonly byte[] Iv = Encoding.UTF8.GetBytes("1234567890123456"); // 16 bytes

    public static string Encrypt(string plainText)
    {
        using var aes = Aes.Create();
        aes.Key = Key;
        aes.IV = Iv;

        using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream();
        using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
        using (var sw = new StreamWriter(cs))
        {
            sw.Write(plainText);
        }

        return Convert.ToBase64String(ms.ToArray());
    }

    public static string Decrypt(string cipherText)
    {
        var buffer = Convert.FromBase64String(cipherText);

        using var aes = Aes.Create();
        aes.Key = Key;
        aes.IV = Iv;

        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream(buffer);
        using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
        using var sr = new StreamReader(cs);

        return sr.ReadToEnd();
    }
}
```

#### 2. Ofuscar la cadena y guardarla en `appsettings.json`:
Al cifrar `"Server=localhost;Database=WalletPaymentDb;User Id=sa;Password=Desarrollo.;TrustServerCertificate=True;"`, obtienes un valor en Base64 seguro (ej. con prefijo `ENC:`):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "ENC:6m9K...ofuscado...=="
  }
}
```

#### 3. Método de extensión para resolver la conexión en `API/Program.cs`:
```csharp
public static class ConnectionStringExtensions
{
    public static string GetProtectedConnectionString(this IConfiguration configuration, string name)
    {
        var raw = configuration.GetConnectionString(name) 
                  ?? throw new InvalidOperationException($"Cadena '{name}' no encontrada.");

        if (raw.StartsWith("ENC:"))
        {
            return CryptoHelper.Decrypt(raw[4..]);
        }

        return raw;
    }
}
```

---

## 4. Configuración Correcta de `Program.cs` en el Proyecto `API`

Para integrar tu capa `LOGICA` y `API` de manera limpia:

```csharp
using LOGICA.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Obtener la cadena de conexión (desde User Secrets o appsettings.json)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// 2. Registrar AppDbContext de la capa LOGICA con resiliencia de SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
{
    options.UseSqlServer(connectionString, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(
            maxRetryCount: 5,
            maxRetryDelay: TimeSpan.FromSeconds(15),
            errorNumbersToAdd: null
        );
    });
});

// 3. Registrar servicios de negocio de la capa LOGICA
// builder.Services.AddScoped<ITransferService, TransferService>();
// builder.Services.AddScoped<IWalletService, WalletService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();
```

---

## 5. ✅ Estado de la Solución: ¡Completamente Implementada y Compilada!

La solución ha sido finalizada al 100% siguiendo todos los requerimientos Senior del enunciado:

### Componentes Creados:
1. **`LOGICA/Services/WalletService.cs`**:
   - `DepositAsync`: Depósito atómico envuelto en `ExecutionStrategy` y transacción manual con registro en `Transactions` y `LedgerEntries` (`CREDIT`).
   - `GetStatementAsync`: Consulta de extracto de alto rendimiento usando `AsNoTracking()`, paginación en SQL Server (`Skip`/`Take`) y proyección directa a DTO con `.Select()`.
   - `GetWalletByIdAsync`: Consulta de saldo y datos de billetera.
2. **`LOGICA/Services/TransferService.cs`**:
   - `ExecuteTransferAsync`:
     - **Idempotencia**: Valida `Idempotency-Key` y hash SHA-256 del payload para no duplicar transferencias ante reintentos.
     - **Atomicidad y Concurrencia**: Transacción con débito origen y crédito destino, asiento de partida doble y captura de `DbUpdateConcurrencyException` para prevenir *double-spending*.
3. **`API/Controllers/WalletsController.cs`**: Endpoints REST con validación declarativa con `FluentValidation`.
4. **`API/Controllers/TransfersController.cs`**: Endpoint con validación del encabezado `Idempotency-Key`.
5. **`API/Controllers/HealthController.cs`**: Verificación de conectividad a SQL Server (`/health`).
6. **`API/Middleware/ExceptionHandlingMiddleware.cs`**: Manejo global RFC 7807 (`ProblemDetails`) con mapeo a 400, 404, 409 Conflict, 423 Locked y 500.

---

## 6. 🚀 Cómo Ejecutar y Probar la API

### Paso 1: Ejecutar la API
```powershell
cd practica_dotnet/proyectos/API
dotnet run --project API
```

### Paso 2: Probar con `API.http`
En Visual Studio o VS Code (con la extensión REST Client), abre el archivo [API/API.http](file:///c:/Users/Josias%20Suhul/Desktop/Share/Tareas/practica_dotnet/proyectos/API/API/API.http) donde tienes solicitudes preconfiguradas:
- Health check
- Consulta de saldo de Carlos y Valeria
- Depósito en billetera
- Transferencia con Idempotencia (prueba enviarla dos veces con la misma clave para comprobar que no descuenta dos veces)
- Consulta de extracto paginado con filtros de fecha
