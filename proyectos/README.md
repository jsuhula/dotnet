# Proyectos de Práctica Técnica (.NET + SQL Server)

En este directorio se encuentran las **dos soluciones completas y compilables** correspondientes a los laboratorios de nivel Senior:

---

## 1. [Laboratorio 1: API REST Fintech & Wallet](API/)
* **Directorio**: `proyectos/API/`
* **Solución**: `API.slnx`
* **Proyectos**:
  - `API/`: Web API con controladores, validaciones `FluentValidation`, middleware `ProblemDetails` y OpenAPI.
  - `LOGICA/`: Servicios de negocio (`WalletService`, `TransferService`), DTOs, seguridad `CryptoHelper`, `AppDbContext` y modelos.
* **Aspectos Técnicos Clave**:
  - Idempotencia vía encabezado `Idempotency-Key` y hash SHA-256.
  - Concurrencia optimista mediante `RowVersion` en SQL Server.
  - Transacciones atómicas de partida doble (*Double-Entry Ledger*).
  - Paginación server-side con `AsNoTracking()` y proyecciones directas en SQL Server.
* **Documentación y Pruebas**: [proyectos/API/README.md](API/README.md) y archivo de pruebas [API/API.http](API/API/API.http).

---

## 2. [Laboratorio 2: Sistema Web de Asignación y Reservas](Lab2_BookingWeb/)
* **Directorio**: `proyectos/Lab2_BookingWeb/`
* **Solución**: `Lab2_BookingWeb.slnx`
* **Proyectos**:
  - `WEB/`: Aplicación ASP.NET Core MVC con vistas interactivas en Bootstrap 5 (`Resources`, `Bookings`, `Create`, `CancelledAudit`, `AuditLogs`).
  - `LOGICA/`: Biblioteca de clases con `BookingDbContext`, `AuditSaveChangesInterceptor`, `BookingService` y modelos.
* **Aspectos Técnicos Clave**:
  - Algoritmo de prevención de solapamientos temporales (*No Overbooking*) evaluado en SQL Server.
  - Auditoría transparente mediante interceptor de EF Core (`AuditSaveChangesInterceptor`) registrando diffs en formato JSON.
  - Borrado lógico (*Soft-Delete*) transparente con `Global Query Filters` (`HasQueryFilter(x => !x.IsDeleted)` e `IgnoreQueryFilters()`).
  - Caché en memoria RAM (`IMemoryCache`) con invalidación tras mutaciones.
* **Documentación y Pruebas**: [proyectos/Lab2_BookingWeb/README.md](Lab2_BookingWeb/README.md).
