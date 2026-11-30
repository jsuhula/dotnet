# Entorno de Práctica Senior: .NET 8/9, EF Core & SQL Server

¡Bienvenido a este entorno de entrenamiento y preparación para pruebas técnicas de nivel **Senior / Lead Software Engineer**!

Este repositorio ha sido configurado especialmente para simular **dos pruebas técnicas reales de 2 horas de duración cada una**, cubriendo tanto una **API REST (Fintech / Pagos)** como un **Sistema Web (Gestión y Asignación de Recursos con Concurrencia y Auditoría)**.

---

## 📁 Estructura del Repositorio

```
practica_dotnet/
│
├── sql/                                                # Scripts de Base de Datos para SQL Server
│   ├── 01_init_database_lab1_api.sql                   # INIT: Esquema, RCSI, Índices Cubrientes y Seed Data (WalletPaymentDb)
│   └── 02_init_database_lab2_web.sql                   # INIT: Esquema, RCSI, Soft-Delete, Índices y Seed Data (BookingAllocationDb)
│
├── enunciados/                                         # Especificaciones de las Pruebas Técnicas (2 horas c/u)
│   ├── README.md                                       # Estrategia de Timeboxing y Rúbrica de Evaluación Senior
│   ├── LAB1_API_REST_WALLET_PAYMENTS.md                # Reto 1: API REST Fintech, Idempotencia y Concurrencia Optimista
│   └── LAB2_SISTEMA_WEB_BOOKING_ALLOCATION.md          # Reto 2: Sistema Web, Solapamiento Temporal y Auditoría Automática
│
├── guias/                                              # Guías Teóricas, Arquitectura y Paso a Paso
│   ├── GUIA_MEJORES_PRACTICAS_NET_SQL.md               # Guía Maestra: EF Core, Rendimiento, SQL Server, RCSI y Patrones
│   ├── GUIA_RESOLUCION_LAB1_API_REST.md                # Paso a paso con código fuente y arquitectura para el Lab 1
│   └── GUIA_RESOLUCION_LAB2_SISTEMA_WEB.md             # Paso a paso con interceptores, caching y queries para el Lab 2
│
└── proyectos/                                          # Directorio donde desarrollarás tus soluciones
    └── README.md                                       # Recomendaciones de estructura de solución (.sln)
```

---

## 🚀 Pasos de Inicio Rápido

### 1. Inicializar las Bases de Datos en SQL Server
Abre SQL Server Management Studio (SSMS), Azure Data Studio o ejecuta vía `sqlcmd`:
- Ejecuta `sql/01_init_database_lab1_api.sql` para crear y sembrar `WalletPaymentDb`.
- Ejecuta `sql/02_init_database_lab2_web.sql` para crear y sembrar `BookingAllocationDb`.

Ambos scripts configuran automáticamente **Read Committed Snapshot Isolation (RCSI)**, índices filtrados y datos de prueba.

### 2. Estudiar la Guía Maestra de Mejores Prácticas
Lee detenidamente [guias/GUIA_MEJORES_PRACTICAS_NET_SQL.md](guias/GUIA_MEJORES_PRACTICAS_NET_SQL.md) para comprender los conceptos que los evaluadores senior buscarán en tu código:
- Por qué nunca usar `SELECT *` o retornar entidades de dominio directo a la API.
- Uso mandatorio de `AsNoTracking()` en lecturas.
- Concurrencia optimista con `RowVersion`.
- Índices cubrientes (`INCLUDE`) e índices filtrados (`WHERE IsDeleted = 0`).
- Prevención de fugas de memoria con dependencias cautivas (*Captive Dependencies*).

### 3. Ejecutar los Laboratorios (Simulacro de 2 Horas)
1. Lee el enunciado en `enunciados/`.
2. Activa un temporizador de 2 horas.
3. Desarrolla tu solución dentro de la carpeta `proyectos/`.
4. Si tienes dudas en la implementación, apóyate en la guía de resolución correspondiente en `guias/`.
