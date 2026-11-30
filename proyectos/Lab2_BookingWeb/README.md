# Laboratorio 2: Sistema Web Senior - Plataforma de Asignación y Reservas en Tiempo Real
**Solución Completa de Referencia (.NET 10 / ASP.NET Core MVC + EF Core + SQL Server)**

Esta solución implementa una plataforma corporativa para la gestión y reserva de recursos críticos (Salas de conferencia, Flota vehicular y Laboratorios especializados), resolviendo problemas de **sobre-reserva (*Overbooking*)**, **borrado lógico (*Soft-Delete*) transparente** y **auditoría automática mediante Interceptores de EF Core**.

---

## 1. 🏛️ Arquitectura de la Solución (`WEB` + `LOGICA`) - 1 Archivo por Clase (Clean Senior Standard)

La solución está completamente modularizada respetando el principio de **un archivo por cada clase, interfaz o DTO**, agrupados por responsabilidad funcional:

```
Lab2_BookingWeb.slnx
├── WEB/                                  # Proyecto Web ASP.NET Core MVC (Presentación)
│   ├── Controllers/
│   │   ├── ResourcesController.cs       # Catálogo con filtrado por categoría y búsqueda
│   │   └── BookingsController.cs        # Gestión de reservas, cancelación y auditoría
│   ├── Views/
│   │   ├── Resources/Index.cshtml       # Vista del catálogo con badges y diseño Bootstrap 5
│   │   ├── Bookings/Index.cshtml        # Reservas activas (filtrado automático de eliminadas)
│   │   ├── Bookings/Create.cshtml       # Formulario con validación y prevención de colisión
│   │   ├── Bookings/CancelledAudit.cshtml# Auditoría de canceladas usando IgnoreQueryFilters()
│   │   └── Bookings/AuditLogs.cshtml    # Visor interactivo de diffs JSON de auditoría
│   ├── Program.cs                       # Registro de DI, Interceptor, DbContext y Cache
│   └── appsettings.json                 # Configuración limpia (credenciales en User Secrets)
│
└── LOGICA/                               # Biblioteca de Clases (Dominio, Datos y Negocio)
    ├── Data/
    │   └── BookingDbContext.cs          # DbContext con Global Query Filters y RowVersion
    ├── Models/
    │   ├── Common/
    │   │   ├── ISoftDeletable.cs        # Interfaz de borrado lógico
    │   │   └── IAuditableEntity.cs      # Interfaz de auditoría automática
    │   ├── Category.cs                  # Entidad Categoría (1 clase por archivo)
    │   ├── Resource.cs                  # Entidad Recurso
    │   ├── Booking.cs                   # Entidad Reserva
    │   ├── User.cs                      # Entidad Usuario
    │   └── AuditLog.cs                  # Entidad Log de Auditoría
    ├── Interceptors/
    │   └── AuditSaveChangesInterceptor.cs # Interceptor que genera JSON Diffs en AuditLogs
    ├── Services/
    │   └── BookingService.cs            # Lógica transaccional, detección de colisión y Cache
    └── DTOs/                            # DTOs modulares por característica
        ├── Categories/
        │   └── CategoryDto.cs
        ├── Resources/
        │   └── ResourceItemDto.cs
        ├── Bookings/
        │   ├── CreateBookingDto.cs
        │   ├── BookingItemDto.cs
        │   └── CancelBookingDto.cs
        └── Audit/
            └── AuditLogItemDto.cs
```

---

## 2. 💎 Implementación de Retos Técnicos Senior

### A. Algoritmo de Prevención de Solapamiento Temporal (*No Overbooking*)
En `LOGICA/Services/BookingService.cs`:
La colisión de horarios entre la nueva reserva y las existentes se evalúa **directamente en el motor de SQL Server** mediante la condición matemática de solapamiento de intervalos temporales:

$$\text{Conflicto} \iff (\text{Start}_{\text{existente}} < \text{End}_{\text{nueva}}) \land (\text{End}_{\text{existente}} > \text{Start}_{\text{nueva}})$$

```csharp
var hasConflict = await _context.Bookings
    .AsNoTracking()
    .AnyAsync(b => b.ResourceId == dto.ResourceId
                && b.Status != "Cancelled"
                && b.StartDateTimeUtc < endUtc
                && b.EndDateTimeUtc > startUtc, ct);
```
Si existe solapamiento, la reserva se rechaza atómicamente y la vista web muestra una alerta clara al usuario.

---

### B. Auditoría Transparente con EF Core Interceptors (`AuditSaveChangesInterceptor`)
En `LOGICA/Interceptors/AuditSaveChangesInterceptor.cs`:
* Los controladores y servicios **no escriben código manual de auditoría**.
* El interceptor hereda de `SaveChangesInterceptor` y en `SavingChangesAsync`:
  1. Recorre `context.ChangeTracker.Entries()`.
  2. Actualiza automáticamente `CreatedAtUtc`, `CreatedBy`, `LastModifiedAtUtc`, `LastModifiedBy` en entidades que implementen `IAuditableEntity`.
  3. Captura los valores originales (`OldValues`) y nuevos (`NewValues`), serializándolos en **formato JSON**.
  4. Inserta un nuevo registro en la tabla `AuditLogs` con `ActionType` (`INSERT`, `UPDATE`, `SOFT_DELETE`), usuario y timestamp UTC dentro de la **misma transacción** del guardado principal.

---

### C. Borrado Lógico (*Soft-Delete*) con Global Query Filters
En `LOGICA/Data/BookingDbContext.cs`:
* Se configuró en el modelo:
  ```csharp
  modelBuilder.Entity<Resource>().HasQueryFilter(r => !r.IsDeleted);
  modelBuilder.Entity<Booking>().HasQueryFilter(b => !b.IsDeleted);
  ```
* Al cancelar una reserva, se marca `IsDeleted = true` y `CancellationReason = reason`.
* **Beneficio**: Las consultas ordinarias del sistema (`_context.Bookings.ToListAsync()`) ignoran automáticamente las reservas canceladas sin necesidad de escribir `WHERE IsDeleted = 0` en cada consulta.
* **Auditoría con `IgnoreQueryFilters()`**: La vista de auditoría de canceladas ejecuta:
  ```csharp
  var cancelled = await _context.Bookings
      .IgnoreQueryFilters()
      .Where(b => b.IsDeleted)
      .ToListAsync();
  ```

---

### D. Caché en Memoria (`IMemoryCache`) con Invalidación
En `LOGICA/Services/BookingService.cs`:
* El catálogo de recursos y categorías se cachea en memoria RAM del servidor con un tiempo relativo de 10 minutos y deslizante de 2 minutos.
* Al registrar un nuevo recurso o modificarlo, la caché se invalida inmediatamente (`_cache.Remove("Booking_Resources_List")`) para garantizar coherencia en tiempo real.

---

## 3. 📦 Diccionario de Paquetes NuGet Utilizados

| Paquete NuGet | Proyecto | Propósito Técnico |
|---|---|---|
| **`Microsoft.EntityFrameworkCore.SqlServer`** | `LOGICA` | Proveedor oficial para SQL Server. Traduce LINQ a T-SQL, gestiona el pool de conexiones y tipos nativos. |
| **`Microsoft.EntityFrameworkCore.Tools`** | `LOGICA` | Habilita comandos en la consola de Visual Studio (`Add-Migration`, `Update-Database`, `Scaffold-DbContext`). |
| **`Microsoft.EntityFrameworkCore.Design`** | `WEB` | Componente de tiempo de diseño necesario en el proyecto ejecutable para que `dotnet ef` inspeccione el DbContext. |
| **`Microsoft.Extensions.Caching.Memory`** | `LOGICA` | Implementación en memoria RAM de `IMemoryCache` para almacenar en caché el catálogo de recursos. |

---

## 4. 🚀 Instrucciones de Ejecución y Pruebas

### Paso 1: Inicializar la Base de Datos
Ejecuta el script SQL en SQL Server:
```sql
-- Ubicado en: practica_dotnet/sql/02_init_database_lab2_web.sql
```

### Paso 2: Compilar y Ejecutar la Aplicación Web
```powershell
cd practica_dotnet/proyectos/Lab2_BookingWeb
dotnet build Lab2_BookingWeb.slnx
dotnet run --project WEB
```

Abre en tu navegador la URL indicada (usualmente `https://localhost:7197` o `http://localhost:5295`).

### Paso 3: Casos de Prueba Senior para Demostrar la Solución
1. **Detección de Solapamiento**:
   - Ve a **"Nueva Reserva"**.
   - Selecciona `[ROOM-BOARD-01] Sala de Directorio Ejecutiva`.
   - Intenta reservar para hoy en un horario que colisione con la reserva de ejemplo de 9:00 AM a 11:00 AM.
   - **Resultado esperado**: La aplicación bloquea la inserción y muestra el mensaje de conflicto de horario.
2. **Cancelación y Soft-Delete**:
   - En **"Reservas Activas"**, haz clic en **"Cancelar"** en cualquiera de las reservas existentes.
   - **Resultado esperado**: La reserva desaparece de la lista activa, pero al ir a **"Canceladas (Soft-Delete)"**, sigue presente en la base de datos con su motivo de cancelación.
3. **Auditoría Automática**:
   - Haz clic en **"Auditoría (Interceptor)"**.
   - **Resultado esperado**: Verás todos los eventos registrados con los JSON Diffs (`NewValues` y `OldValues`) generados de forma automática.
