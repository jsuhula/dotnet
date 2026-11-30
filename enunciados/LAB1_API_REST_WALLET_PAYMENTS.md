# Laboratorio 1: REST API Senior - Motor de Transacciones y Billetera Virtual Fintech

- **Perfil**: Senior Backend .NET Developer / Software Architect
- **Tiempo Límite**: 2 Horas
- **Tecnologías**: .NET 8 o .NET 9, C# 12/13, Entity Framework Core, SQL Server 2019/2022
- **Base de Datos**: `WalletPaymentDb` (Script de inicialización provisto en `sql/01_init_database_lab1_api.sql`)

---

## 1. Contexto del Negocio

Una compañía Fintech te contrata para liderar el rediseño del núcleo transaccional de su billetera virtual (Digital Wallet). El sistema actual sufre de problemas de concurrencia cuando múltiples usuarios o pasarelas ejecutan transferencias en el mismo instante sobre una misma cuenta, generando ocasionalmente **saldos negativos** o **doble acreditación de fondos** (*double-spending*).

Tu misión es construir una Web API de alto rendimiento y grado bancario que garantice **consistencia ácida**, **control estricto de concurrencia optimista**, **idempotencia en transferencias** y **consultas paginadas ultraeficientes**.

---

## 2. Requerimientos Funcionales

Debes implementar los siguientes endpoints en tu API REST:

### RF-1: Depósito en Billetera
- **Ruta**: `POST /api/v1/wallets/{id}/deposit`
- **Request Body**:
  ```json
  {
    "amount": 250.00,
    "description": "Depósito bancario SPEI / Transferencia ACH"
  }
  ```
- **Reglas**:
  - El monto debe ser estrictamente mayor a 0.00.
  - La billetera debe existir y no estar bloqueada (`IsLocked == false`).
  - Actualiza el saldo de la billetera.
  - Registra una transacción tipo `DEPOSIT` en la tabla `Transactions`.
  - Registra el asiento contable en `LedgerEntries` con `EntryType = 'CREDIT'` y el `BalanceAfter` calculado.
  - Todo debe ocurrir dentro de una misma transacción de base de datos atómica.

### RF-2: Transferencia entre Billeteras (Core Financiero)
- **Ruta**: `POST /api/v1/transfers`
- **Headers Obligatorios**:
  - `Idempotency-Key`: UUID/GUID enviado por el cliente para prevenir duplicidad ante reintentos de red.
- **Request Body**:
  ```json
  {
    "sourceWalletId": "11111111-1111-1111-1111-111111111111",
    "destinationWalletId": "22222222-2222-2222-2222-222222222222",
    "amount": 150.00,
    "description": "Pago de servicios profesionales"
  }
  ```
- **Reglas Críticas de Negocio (Senior Level)**:
  1. **Idempotencia**: Si el cliente reintenta la petición con el mismo `Idempotency-Key` en los siguientes 60 minutos, la API **no debe volver a transferir dinero**. Debe devolver la respuesta original previamente almacenada con el mismo código HTTP.
  2. **Validación de Fondos y Moneda**: La billetera origen debe tener saldo suficiente (`Balance >= amount`). Ambas billeteras deben manejar la misma moneda. No se permiten transferencias a la misma billetera origen.
  3. **Concurrencia Optimista**: Utilizar la columna `RowVersion` de la tabla `Wallets`. Si dos transferencias intentan modificar la misma billetera origen simultáneamente, una debe ganar y la otra debe ser detectada via `DbUpdateConcurrencyException`, devolviendo un código `409 Conflict` estructurado o aplicando una política de reintento controlada.
  4. **Contabilidad de Partida Doble (Double-Entry Ledger)**:
     - Débito a la billetera origen (`EntryType = 'DEBIT'`).
     - Crédito a la billetera destino (`EntryType = 'CREDIT'`).
     - Creación del registro en `Transactions` (`Status = 'COMPLETED'`).
  5. **Atomicidad**: Si cualquiera de las operaciones falla, ninguna modificación debe persistirse en la base de datos (Rollback total).

### RF-3: Consulta de Estado de Cuenta / Historial de Movimientos
- **Ruta**: `GET /api/v1/wallets/{id}/statement?pageNumber=1&pageSize=10&fromDate=2026-01-01&toDate=2026-12-31`
- **Reglas**:
  - Consulta de solo lectura: **MANDATORIO** usar `AsNoTracking()`.
  - Proyección directa mediante `.Select(x => new StatementItemDto { ... })` para evitar traer columnas o entidades innecesarias.
  - Paginación del lado del servidor SQL (`OFFSET ... ROWS FETCH NEXT ... ROWS ONLY`).
  - Retornar metadatos de paginación: `TotalRecords`, `TotalPages`, `CurrentPage`, `HasNextPage`, `HasPreviousPage` y la lista de registros `Items`.

### RF-4: Health Check Activo
- **Ruta**: `GET /health`
- **Reglas**:
  - Verificar que la conexión a SQL Server esté operativa (`SELECT 1`). Devolver `Healthy` (HTTP 200) o `Unhealthy` (HTTP 503).

---

## 3. Requerimientos No Funcionales y Criterios de Excelencia Senior

1. **Clean Architecture o Vertical Slice**:
   - Estructuración limpia del proyecto (evitar juntar lógica de acceso a datos dentro de los endpoints).
2. **Entity Framework Core Best Practices**:
   - Mapeo exclusivo con Fluent API (`IEntityTypeConfiguration<T>`). No contaminar entidades de dominio con atributos `[Table]` o `[Column]`.
   - Concurrencia optimista explícita: `builder.Property(w => w.RowVersion).IsRowVersion();`
   - Resiliencia en conexión con `EnableRetryOnFailure`.
3. **Manejo Uniforme de Errores (RFC 7807 ProblemDetails)**:
   - Los errores 400 (validación), 404 (no encontrado), 409 (conflicto de concurrencia) y 500 deben seguir el formato estándar ProblemDetails.
4. **Validación Declarativa**:
   - Uso de `FluentValidation` desacoplado de los DTOs.
5. **Configuración de Conexión Segura**:
   - Cadena de conexión en `appsettings.json` o User Secrets, nunca hardcodeada.

---

## 4. Entregables Esperados al finalizar las 2 Horas

1. Código fuente en la carpeta `practica_dotnet/proyectos/Lab1_WalletApi`.
2. Archivo `README.md` dentro de la solución explicando:
   - Instrucciones de ejecución (`dotnet run` o Docker).
   - Cadena de conexión empleada.
   - Demostración de cómo se probó la concurrencia optimista o la idempotencia (ej. colección Postman, archivo `.http` o comando curl).
