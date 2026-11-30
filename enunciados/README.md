# Enunciados de Pruebas Técnicas Senior (.NET + SQL Server)

Bienvenido a la sección de pruebas técnicas para perfil **Senior .NET Developer / Tech Lead**.

Estas pruebas han sido diseñadas simulando un proceso de selección real de alta exigencia (empresas Fintech, SaaS empresarial, banca o consultoría internacional). El tiempo estimado para cada una es de **2 horas reloj**.

---

## ⏱️ Estrategia de Timeboxing recomendada (2 Horas)

En una prueba técnica senior de 2 horas no se espera que construyas una aplicación de 50 entidades, sino que **las pocas entidades y flujos solicitados demuestren dominio absoluto de arquitectura, concurrencia, rendimiento y código limpio**:

| Rango de Tiempo | Actividad Crítica | Entregable Clave |
|---|---|---|
| **00:00 - 00:15** | Setup de solución, inyección de dependencias y DbContext | Solución compilable con conexión a SQL Server probada |
| **00:15 - 00:40** | Modelado de Dominio, Fluent API y Contratos (DTOs/Commands) | Configuraciones `IEntityTypeConfiguration<T>` limpias |
| **00:40 - 01:25** | Lógica de Negocio Núcleo (Transacciones, Concurrencia, Reglas) | Transacciones atómicas, `RowVersion`, control de errores |
| **01:25 - 01:45** | Endpoints/Controladores, Middleware `ProblemDetails`, Validaciones | FluentValidation y respuestas HTTP consistentes |
| **01:45 - 02:00** | Pruebas (Swagger / Unit Tests / Postman) y Documentación | Verificación de concurrencia y script de ejecución |

---

## 📊 Rúbrica de Evaluación que aplicará el Tech Lead / Evaluador

| Dimensión | Nivel Junior / Mid (Rechazado) | Nivel Senior (Aprobado con Distinción) |
|---|---|---|
| **Entity Framework Core** | Uso de DataAnnotations en entidades de dominio; `AsTracking()` por defecto en consultas GET; llamadas a `ToList()` en memoria antes de filtrar o proyectar (N+1 queries); consultas lentas por falta de índices. | Fluent API desacoplada; `AsNoTracking()` en lecturas; proyecciones explícitas con `.Select()`; uso de `RowVersion` para concurrencia optimista; control de reintentos (`EnableRetryOnFailure`). |
| **SQL Server** | Confianza ciega en EF sin conocer el esquema; uso de `FLOAT` o `INT` para dinero; llaves primarias con `GUID` aleatorio fragmentando el Clustered Index; bloqueos masivos por transacciones largas. | Tipos precisos (`DECIMAL(18,4)`, `DATETIME2`); RCSI habilitado; índices filtrados (`WHERE IsDeleted = 0`) e índices cubrientes (`INCLUDE`); aislamiento de transacciones adecuado. |
| **Manejo de Errores** | Bloques `try/catch` vacíos o devolviendo `500 Internal Server Error` sin formato; devolver excepciones internas con trazas de SQL al cliente. | Middleware global o `IExceptionHandler` devolviendo RFC 7807 (`ProblemDetails`), mapeo controlado de excepciones de dominio y de concurrencia (`DbUpdateConcurrencyException`). |
| **Arquitectura y DI** | Controladores gigantes tipo "God Controllers" con lógica SQL adentro; ciclos de vida de DI mal configurados (ej. DbContext Scoped inyectado en un Singleton). | Separación limpia de responsabilidades (Vertical Slice / Clean Architecture / CQRS); inyección limpia; validación desacoplada con FluentValidation. |
| **Concurrencia & Resiliencia** | Asumir que nadie ejecutará transferencias o reservas en el mismo milisegundo (Race conditions). | Detección atómica de colisiones, idempotencia por clave de encabezado HTTP, bloqueo o validación de versión con `RowVersion`. |

---

## 📂 Contenido de los Laboratorios

1. **[LAB 1: REST API - Motor de Transacciones y Billetera Virtual (Fintech)](./LAB1_API_REST_WALLET_PAYMENTS.md)**
   - *Foco*: Concurrencia optimista, transacciones atómicas dobles (débito/crédito), Idempotencia y proyecciones de alto rendimiento.
   - *Script SQL*: `../sql/01_init_database_lab1_api.sql`

2. **[LAB 2: Sistema Web - Plataforma de Reservas y Gestión de Recursos en Tiempo Real](./LAB2_SISTEMA_WEB_BOOKING_ALLOCATION.md)**
   - *Foco*: Detección de solapamiento temporal de rangos en SQL Server, Interceptores de EF Core para auditoría automática, Soft-Delete con Global Query Filters y Caching.
   - *Script SQL*: `../sql/02_init_database_lab2_web.sql`
