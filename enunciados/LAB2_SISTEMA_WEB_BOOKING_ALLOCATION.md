# Laboratorio 2: Sistema Web Senior - Plataforma de Asignación y Reservas en Tiempo Real

- **Perfil**: Senior Fullstack .NET Developer / Lead Software Engineer
- **Tiempo Límite**: 2 Horas
- **Tecnologías**: .NET 8 o .NET 9 (ASP.NET Core MVC con Razor Views o Blazor WebApp / Server), Entity Framework Core, SQL Server 2019/2022
- **Base de Datos**: `BookingAllocationDb` (Script de inicialización provisto en `sql/02_init_database_lab2_web.sql`)

---

## 1. Contexto del Negocio

Una corporación multinacional requiere una plataforma web para la gestión y reserva de recursos críticos compartidos:
- **Salas de Juntas Ejecutivas y Videoconferencias**
- **Flota Vehicular Corporativa**
- **Laboratorios y Estaciones de Pruebas de Alta Especialidad**

El problema actual es que el sistema anterior permitía **sobre-reservas (overbooking)** cuando dos colaboradores intentaban reservar el mismo recurso en horarios que se solapaban. Además, los administradores no tenían trazabilidad de quién modificaba o eliminaba reservas, y las eliminaciones accidentales de recursos borraban permanentemente el histórico.

Tu misión es desarrollar un sistema web interactivo, robusto y profesional que resuelva de forma definitiva estos retos utilizando las capacidades avanzadas de **Entity Framework Core** y **SQL Server**.

---

## 2. Requerimientos Funcionales

### RF-1: Catálogo de Recursos con Filtros Dinámicos y Caching
- **Vista Principal**:
  - Listado de recursos con su código (`ROOM-BOARD-01`, `VEH-SUV-004`, etc.), nombre, categoría, capacidad, ubicación y estado de disponibilidad.
  - Filtro por Categoría (Dropdown) y buscador de texto por Código o Nombre.
  - **Requisito Senior de Performance**: Implementar Caching en memoria (`IMemoryCache`) para el catálogo de categorías y recursos.
    - El catálogo de categorías debe tener un tiempo de expiración relativo (ej. 15 minutos).
    - Si un administrador registra un nuevo recurso o edita uno existente, la caché debe ser **invalidada inmediatamente** para reflejar los cambios en tiempo real.

### RF-2: Módulo de Reservas y Detección de Solapamiento Temporal (Core Rule)
- **Formulario de Reserva**:
  - Selección de Recurso, Título de la reunión/actividad, Propósito, Fecha/Hora de Inicio (UTC/Local) y Fecha/Hora de Fin.
- **Regla Matemática y Algorítmica de Conflicto de Horarios**:
  - Dos reservas para el mismo recurso entran en conflicto si y solo si:
    $$\text{Existe conflicto} \iff (\text{Start}_{\text{nueva}} < \text{End}_{\text{existente}}) \land (\text{End}_{\text{nueva}} > \text{Start}_{\text{existente}})$$
  - Esta validación debe ejecutarse directamente en SQL Server mediante EF Core con una consulta atómica de verificación previa a la inserción, considerando únicamente reservas con `Status IN ('Confirmed', 'PendingApproval')` y `IsDeleted == false`.
  - Si existe conflicto, la interfaz debe mostrar un mensaje de error claro indicando: *"El recurso ya se encuentra reservado en el rango seleccionado por otro usuario"*.

### RF-3: Borrado Lógico (Soft-Delete) con Global Query Filters
- **Acción**: Cancelar o Eliminar Reserva / Desactivar Recurso.
- **Reglas**:
  - La entidad nunca debe ejecutarse con `DELETE FROM Bookings` en SQL.
  - Debe marcarse `IsDeleted = true` y completarse la fecha y usuario de cancelación.
  - En el `DbContext`, configurar un **Global Query Filter**:
    ```csharp
    builder.Entity<Booking>().HasQueryFilter(b => !b.IsDeleted);
    builder.Entity<Resource>().HasQueryFilter(r => !r.IsDeleted);
    ```
  - Las consultas regulares del sistema (listados, calendarios, validaciones) ignorarán de forma automática los eliminados sin necesidad de repetir `where b.IsDeleted == false` en cada controlador.
  - Proveer una vista especial para el Administrador que use `.IgnoreQueryFilters()` para auditar reservas canceladas/eliminadas.

### RF-4: Auditoría Transparente Automática con EF Core Interceptors
- **Regla Senior**:
  - El controlador de la aplicación **NO debe llamar manualmente** a servicios de auditoría.
  - Se debe implementar un `SaveChangesInterceptor` (o sobrescribir `SaveChangesAsync` en el `DbContext`) que:
    1. Detecte todas las entidades añadidas, modificadas o marcadas como eliminadas.
    2. Capture automáticamente: `EntityName`, `EntityId`, `ActionType` (`INSERT`, `UPDATE`, `SOFT_DELETE`), fecha UTC y el usuario actual (`IHttpContextAccessor` o identidad simulada).
    3. Serialice los valores anteriores (`OldValues`) y nuevos (`NewValues`) en formato JSON.
    4. Guarde el registro resultante en la tabla `AuditLogs` dentro de la **misma transacción** del guardado principal.

---

## 3. Requerimientos No Funcionales y Criterios de Evaluación Senior

1. **Arquitectura y Limpieza**:
   - Separación clara entre capas (Dominio, Infraestructura/Datos, Presentación Web).
   - Uso de ViewModels / DTOs limpios (nunca exponer las entidades de EF directamente a las vistas).
2. **Eficiencia en Consultas EF Core**:
   - Uso estricto de `.AsNoTracking()` para todas las vistas de solo lectura.
   - Proyecciones con `.Select()` para alimentar los ViewModels de la tabla.
   - Paginación server-side.
3. **Manejo de Concurrencia Optimista**:
   - Control de `RowVersion` en `Resource` y `Booking` para evitar colisiones si dos administradores editan el mismo recurso en paralelo.
4. **Experiencia de Usuario (UI/UX)**:
   - Interfaz limpia con Bootstrap 5, Tailwind o componentes Blazor.
   - Notificaciones amigables (Toast / Alertas) ante éxito o conflicto de reserva.

---

## 4. Entregables Esperados al finalizar las 2 Horas

1. Código fuente en la carpeta `practica_dotnet/proyectos/Lab2_BookingWeb`.
2. Archivo `README.md` con:
   - Instrucciones para levantar la aplicación web.
   - Capturas de pantalla o explicación de los flujos de creación de reserva y auditoría automática.
