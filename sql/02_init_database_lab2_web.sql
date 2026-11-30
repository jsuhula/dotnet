-- ==============================================================================
-- SCRIPT DE INICIALIZACION: LABORATORIO 2 - SISTEMA WEB DE RESERVAS Y GESTION
-- Nivel: Senior Fullstack (.NET 8/9 + ASP.NET Core MVC / Blazor + SQL Server)
-- Autor: Senior Architecture Guidelines
-- ==============================================================================

USE master;
GO

-- 1. Crear Base de Datos si no existe
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'BookingAllocationDb')
BEGIN
    CREATE DATABASE BookingAllocationDb
    COLLATE Latin1_General_100_BIN2_UTF8;
    PRINT 'Base de datos BookingAllocationDb creada exitosamente.';
END
GO

USE BookingAllocationDb;
GO

-- 2. MEJOR PRACTICA SENIOR: Habilitar READ COMMITTED SNAPSHOT ISOLATION (RCSI)
IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = N'BookingAllocationDb') = 0
BEGIN
    ALTER DATABASE BookingAllocationDb SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
    PRINT 'Read Committed Snapshot Isolation (RCSI) activado.';
END
GO

-- 3. Limpieza de tablas previas
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NOT NULL DROP TABLE dbo.AuditLogs;
IF OBJECT_ID(N'dbo.Bookings', N'U') IS NOT NULL DROP TABLE dbo.Bookings;
IF OBJECT_ID(N'dbo.Resources', N'U') IS NOT NULL DROP TABLE dbo.Resources;
IF OBJECT_ID(N'dbo.Categories', N'U') IS NOT NULL DROP TABLE dbo.Categories;
IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL DROP TABLE dbo.Users;
GO

-- 4. Creación de Tablas con Soporte para Auditoría, Soft-Delete y Concurrencia

-- 4.1. TABLA: Users
CREATE TABLE dbo.Users
(
    Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY CLUSTERED,
    FullName        NVARCHAR(150) NOT NULL,
    Email           NVARCHAR(150) NOT NULL,
    Department      NVARCHAR(100) NOT NULL,
    Role            VARCHAR(30) NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN ('Admin', 'Operator', 'Employee')),
    IsActive        BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAtUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_Users_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT UQ_Users_Email UNIQUE (Email)
);
GO

-- 4.2. TABLA: Categories (Categorías de Recursos: Salas, Vehículos, Equipamiento Médico)
CREATE TABLE dbo.Categories
(
    Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED,
    Name            NVARCHAR(100) NOT NULL,
    Description     NVARCHAR(300) NULL,
    IsActive        BIT NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1),
    
    CONSTRAINT UQ_Categories_Name UNIQUE (Name)
);
GO

-- 4.3. TABLA: Resources (Recursos reservables con control de concurrencia y Soft-Delete)
CREATE TABLE dbo.Resources
(
    Id                  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Resources PRIMARY KEY CLUSTERED,
    CategoryId          INT NOT NULL,
    Code                VARCHAR(30) NOT NULL,
    Name                NVARCHAR(150) NOT NULL,
    Location            NVARCHAR(150) NOT NULL,
    Capacity            INT NOT NULL CONSTRAINT DF_Resources_Capacity DEFAULT (1),
    RequiresApproval    BIT NOT NULL CONSTRAINT DF_Resources_RequiresApproval DEFAULT (0),
    IsAvailable         BIT NOT NULL CONSTRAINT DF_Resources_IsAvailable DEFAULT (1),
    
    -- Campos de Auditoría Automática
    CreatedAtUtc        DATETIME2(7) NOT NULL CONSTRAINT DF_Resources_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    CreatedBy           NVARCHAR(100) NOT NULL CONSTRAINT DF_Resources_CreatedBy DEFAULT ('SYSTEM'),
    LastModifiedAtUtc   DATETIME2(7) NULL,
    LastModifiedBy      NVARCHAR(100) NULL,
    
    -- Soft-Delete
    IsDeleted           BIT NOT NULL CONSTRAINT DF_Resources_IsDeleted DEFAULT (0),
    DeletedAtUtc        DATETIME2(7) NULL,
    DeletedBy           NVARCHAR(100) NULL,

    -- Control de Concurrencia Optimista
    RowVersion          ROWVERSION NOT NULL,

    CONSTRAINT UQ_Resources_Code UNIQUE (Code),
    CONSTRAINT FK_Resources_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories(Id)
);
GO

-- Índice Filtrado para recursos activos no eliminados (Performance Senior)
CREATE NONCLUSTERED INDEX IXF_Resources_Active
ON dbo.Resources(CategoryId, IsAvailable)
INCLUDE (Code, Name, Capacity, Location)
WHERE IsDeleted = 0;
GO

-- 4.4. TABLA: Bookings (Reservas con prevención de solapamiento temporal)
CREATE TABLE dbo.Bookings
(
    Id                  BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Bookings PRIMARY KEY CLUSTERED,
    BookingReference    VARCHAR(36) NOT NULL CONSTRAINT DF_Bookings_Reference DEFAULT (CONVERT(VARCHAR(36), NEWID())),
    ResourceId          INT NOT NULL,
    UserId              INT NOT NULL,
    Title               NVARCHAR(150) NOT NULL,
    Purpose             NVARCHAR(500) NULL,
    StartDateTimeUtc    DATETIME2(7) NOT NULL,
    EndDateTimeUtc      DATETIME2(7) NOT NULL,
    [Status]            VARCHAR(20) NOT NULL CONSTRAINT DF_Bookings_Status DEFAULT ('Confirmed')
                        CONSTRAINT CK_Bookings_Status CHECK ([Status] IN ('Confirmed', 'PendingApproval', 'Cancelled', 'Completed')),
    
    -- Campos de Auditoría Automática
    CreatedAtUtc        DATETIME2(7) NOT NULL CONSTRAINT DF_Bookings_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    CreatedBy           NVARCHAR(100) NOT NULL,
    LastModifiedAtUtc   DATETIME2(7) NULL,
    LastModifiedBy      NVARCHAR(100) NULL,

    -- Soft-Delete
    IsDeleted           BIT NOT NULL CONSTRAINT DF_Bookings_IsDeleted DEFAULT (0),
    CancellationReason  NVARCHAR(300) NULL,
    DeletedAtUtc        DATETIME2(7) NULL,
    DeletedBy           NVARCHAR(100) NULL,

    -- Concurrencia Optimista
    RowVersion          ROWVERSION NOT NULL,

    CONSTRAINT UQ_Bookings_Reference UNIQUE (BookingReference),
    CONSTRAINT FK_Bookings_Resources FOREIGN KEY (ResourceId) REFERENCES dbo.Resources(Id),
    CONSTRAINT FK_Bookings_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(Id),
    CONSTRAINT CK_Bookings_TimeRange CHECK (EndDateTimeUtc > StartDateTimeUtc)
);
GO

-- MEJOR PRACTICA SENIOR: Índice filtrado para detección de colisiones de horario ultrarrápida
-- Al buscar colisiones para un recurso en un rango [NuevoInicio, NuevoFin]:
-- Condición de solapamiento: (StartDateTimeUtc < @NuevoFin AND EndDateTimeUtc > @NuevoInicio)
CREATE NONCLUSTERED INDEX IXF_Bookings_ConflictDetection
ON dbo.Bookings(ResourceId, StartDateTimeUtc, EndDateTimeUtc)
INCLUDE (UserId, Title, [Status])
WHERE IsDeleted = 0 AND [Status] IN ('Confirmed', 'PendingApproval');
GO

-- 4.5. TABLA: AuditLogs (Trazabilidad completa de auditoría generada por EF Interceptor)
CREATE TABLE dbo.AuditLogs
(
    Id              BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY CLUSTERED,
    EntityName      VARCHAR(100) NOT NULL,
    EntityId        VARCHAR(100) NOT NULL,
    ActionType      VARCHAR(20) NOT NULL CONSTRAINT CK_AuditLogs_Action CHECK (ActionType IN ('INSERT', 'UPDATE', 'DELETE', 'SOFT_DELETE')),
    OldValues       NVARCHAR(MAX) NULL,
    NewValues       NVARCHAR(MAX) NULL,
    AffectedColumns NVARCHAR(MAX) NULL,
    UserId          NVARCHAR(100) NOT NULL,
    TimestampUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_AuditLogs_Timestamp DEFAULT (SYSUTCDATETIME())
);
GO

CREATE NONCLUSTERED INDEX IX_AuditLogs_Entity
ON dbo.AuditLogs(EntityName, EntityId, TimestampUtc DESC);
GO

-- 5. DATOS SEMILLA (Seed Data - 100% Declarativo sin variables de lote)
INSERT INTO dbo.Users (FullName, Email, Department, Role)
VALUES 
    (N'Elena Morales (Admin)', N'elena.morales@company.local', N'TI y Operaciones', 'Admin'),
    (N'Roberto Gómez (Líder Proyecto)', N'roberto.gomez@company.local', N'Ingeniería', 'Employee'),
    (N'Dra. Claudia Santos', N'claudia.santos@company.local', N'I+D y Laboratorios', 'Operator');
GO

INSERT INTO dbo.Categories (Name, Description)
VALUES 
    (N'Salas de Conferencia y Juntas', N'Espacios ejecutivos para reuniones presenciales o híbridas'),
    (N'Flota Vehicular Corporativa', N'Vehículos asignables para visitas a clientes o logística'),
    (N'Laboratorios y Equipamiento Especializado', N'Recursos de alta disponibilidad para investigación');
GO

-- Insertar Recursos resolviendo CategoryId mediante subconsulta
INSERT INTO dbo.Resources (CategoryId, Code, Name, Location, Capacity, RequiresApproval, IsAvailable)
SELECT c.Id, 'ROOM-BOARD-01', N'Sala de Directorio Ejecutiva', N'Edificio Central - Piso 5', 16, 1, 1
FROM dbo.Categories c WHERE c.Name LIKE N'Salas%'
UNION ALL
SELECT c.Id, 'ROOM-INNOV-02', N'Sala de Innovación & Brainstorming', N'Edificio Anexo - Piso 2', 8, 0, 1
FROM dbo.Categories c WHERE c.Name LIKE N'Salas%'
UNION ALL
SELECT c.Id, 'VEH-SUV-004', N'Toyota RAV4 Híbrida 2024', N'Estacionamiento Subterráneo S-1', 5, 1, 1
FROM dbo.Categories c WHERE c.Name LIKE N'Flota%'
UNION ALL
SELECT c.Id, 'VEH-VAN-002', N'Ford Transit 12 Pasajeros', N'Estacionamiento Subterráneo S-2', 12, 1, 1
FROM dbo.Categories c WHERE c.Name LIKE N'Flota%'
UNION ALL
SELECT c.Id, 'LAB-ELECTRONIC-1', N'Estación de Diagnóstico y Soldadura SMD', N'Laboratorio I+D Lab 3', 3, 0, 1
FROM dbo.Categories c WHERE c.Name LIKE N'Laboratorios%';
GO

-- Insertar Reservas de ejemplo resolviendo ResourceId y UserId mediante subconsultas directas
INSERT INTO dbo.Bookings (ResourceId, UserId, Title, Purpose, StartDateTimeUtc, EndDateTimeUtc, [Status], CreatedBy)
SELECT 
    r.Id,
    u.Id,
    N'Revisión Trimestral de Arquitectura',
    N'Presentación de Roadmap a la Dirección',
    DATEADD(HOUR, 9, CAST(CAST(GETUTCDATE() AS DATE) AS DATETIME2(7))),
    DATEADD(HOUR, 11, CAST(CAST(GETUTCDATE() AS DATE) AS DATETIME2(7))),
    'Confirmed',
    'roberto.gomez@company.local'
FROM dbo.Resources r
CROSS JOIN dbo.Users u
WHERE r.Code = 'ROOM-BOARD-01' AND u.Email = N'roberto.gomez@company.local'
UNION ALL
SELECT 
    r.Id,
    u.Id,
    N'Visita a Planta de Ensamblaje',
    N'Auditoría de sensores en campo',
    DATEADD(HOUR, 14, DATEADD(DAY, 1, CAST(CAST(GETUTCDATE() AS DATE) AS DATETIME2(7)))),
    DATEADD(HOUR, 17, DATEADD(DAY, 1, CAST(CAST(GETUTCDATE() AS DATE) AS DATETIME2(7)))),
    'Confirmed',
    'claudia.santos@company.local'
FROM dbo.Resources r
CROSS JOIN dbo.Users u
WHERE r.Code = 'VEH-SUV-004' AND u.Email = N'claudia.santos@company.local';
GO

PRINT '==========================================================';
PRINT 'BASE DE DATOS [BookingAllocationDb] INICIALIZADA CON EXITO';
PRINT '==========================================================';
