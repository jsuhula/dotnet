-- ==============================================================================
-- SCRIPT DE INICIALIZACION: LABORATORIO 1 - FINTECH WALLET & TRANSACTIONS API
-- Nivel: Senior Backend (.NET 8/9 + SQL Server + EF Core)
-- Autor: Senior Architecture Guidelines
-- ==============================================================================

USE master;
GO

-- 1. Crear Base de Datos si no existe
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'WalletPaymentDb')
BEGIN
    CREATE DATABASE WalletPaymentDb
    COLLATE Latin1_General_100_BIN2_UTF8;
    PRINT 'Base de datos WalletPaymentDb creada exitosamente.';
END
GO

USE WalletPaymentDb;
GO

-- 2. MEJOR PRACTICA SENIOR: Habilitar READ COMMITTED SNAPSHOT ISOLATION (RCSI)
-- Evita bloqueos de lectura/escritura (los lectores no bloquean a los escritores y viceversa)
IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = N'WalletPaymentDb') = 0
BEGIN
    ALTER DATABASE WalletPaymentDb SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
    PRINT 'Read Committed Snapshot Isolation (RCSI) activado.';
END
GO

-- 3. Limpieza de tablas previas (para permitir re-ejecución limpia)
IF OBJECT_ID(N'dbo.LedgerEntries', N'U') IS NOT NULL DROP TABLE dbo.LedgerEntries;
IF OBJECT_ID(N'dbo.Transactions', N'U') IS NOT NULL DROP TABLE dbo.Transactions;
IF OBJECT_ID(N'dbo.IdempotencyKeys', N'U') IS NOT NULL DROP TABLE dbo.IdempotencyKeys;
IF OBJECT_ID(N'dbo.Wallets', N'U') IS NOT NULL DROP TABLE dbo.Wallets;
IF OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL DROP TABLE dbo.Users;
GO

-- 4. Creación de Tablas con Tipos de Datos y Restricciones Estrictas

-- 4.1. TABLA: Users
CREATE TABLE dbo.Users
(
    Id              INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY CLUSTERED,
    Email           NVARCHAR(150) NOT NULL,
    FullName        NVARCHAR(150) NOT NULL,
    IsActive        BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedAtUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_Users_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT UQ_Users_Email UNIQUE (Email)
);
GO

-- 4.2. TABLA: Wallets (Billeteras con Concurrencia Optimista via ROWVERSION)
CREATE TABLE dbo.Wallets
(
    Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Wallets PRIMARY KEY NONCLUSTERED CONSTRAINT DF_Wallets_Id DEFAULT (NEWSEQUENTIALID()),
    UserId          INT NOT NULL,
    Currency        VARCHAR(3) NOT NULL CONSTRAINT CK_Wallets_Currency CHECK (Currency IN ('USD', 'EUR', 'GTQ', 'MXN')),
    Balance         DECIMAL(18,4) NOT NULL CONSTRAINT DF_Wallets_Balance DEFAULT (0.0000),
    IsLocked        BIT NOT NULL CONSTRAINT DF_Wallets_IsLocked DEFAULT (0),
    CreatedAtUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_Wallets_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    UpdatedAtUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_Wallets_UpdatedAtUtc DEFAULT (SYSUTCDATETIME()),
    
    -- Columna de control de concurrencia optimista nativa para EF Core
    RowVersion      ROWVERSION NOT NULL,

    CONSTRAINT FK_Wallets_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    CONSTRAINT CK_Wallets_Balance_NonNegative CHECK (Balance >= 0.0000) -- Evita saldos negativos a nivel de motor de BD
);
GO

-- Índice clustered por UserId (acceso frecuente y clave foránea de alta selectividad)
CREATE CLUSTERED INDEX CIX_Wallets_UserId ON dbo.Wallets(UserId);
GO

-- 4.3. TABLA: IdempotencyKeys (Garantía de idempotencia para pagos concurrentes)
CREATE TABLE dbo.IdempotencyKeys
(
    [Key]           VARCHAR(100) NOT NULL CONSTRAINT PK_IdempotencyKeys PRIMARY KEY CLUSTERED,
    RequestPath     NVARCHAR(200) NOT NULL,
    RequestHash     VARCHAR(64) NOT NULL, -- SHA-256 del payload para validar si reintentan con cuerpo diferente
    StatusCode      INT NOT NULL,
    ResponseBody    NVARCHAR(MAX) NOT NULL,
    CreatedAtUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_IdempotencyKeys_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    ExpiresAtUtc    DATETIME2(7) NOT NULL
);
GO

CREATE NONCLUSTERED INDEX IX_IdempotencyKeys_ExpiresAtUtc ON dbo.IdempotencyKeys(ExpiresAtUtc);
GO

-- 4.4. TABLA: Transactions (Cabecera de la transacción de transferencia/depósito/retiro)
CREATE TABLE dbo.Transactions
(
    Id                      BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Transactions PRIMARY KEY CLUSTERED,
    TransactionReference    VARCHAR(50) NOT NULL,
    SourceWalletId          UNIQUEIDENTIFIER NULL,
    DestinationWalletId     UNIQUEIDENTIFIER NULL,
    Amount                  DECIMAL(18,4) NOT NULL CONSTRAINT CK_Transactions_Amount CHECK (Amount > 0.0000),
    Currency                VARCHAR(3) NOT NULL,
    TransactionType         VARCHAR(20) NOT NULL CONSTRAINT CK_Transactions_Type CHECK (TransactionType IN ('DEPOSIT', 'TRANSFER', 'WITHDRAWAL')),
    [Status]                VARCHAR(20) NOT NULL CONSTRAINT CK_Transactions_Status CHECK ([Status] IN ('PENDING', 'COMPLETED', 'FAILED', 'REVERSED')),
    FailureReason           NVARCHAR(250) NULL,
    CreatedAtUtc            DATETIME2(7) NOT NULL CONSTRAINT DF_Transactions_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT UQ_Transactions_Reference UNIQUE (TransactionReference),
    CONSTRAINT FK_Transactions_SourceWallet FOREIGN KEY (SourceWalletId) REFERENCES dbo.Wallets(Id),
    CONSTRAINT FK_Transactions_DestinationWallet FOREIGN KEY (DestinationWalletId) REFERENCES dbo.Wallets(Id)
);
GO

-- Índices de consulta de transacciones con columnas cubrientes (Covering Indexes)
CREATE NONCLUSTERED INDEX IX_Transactions_SourceWallet 
ON dbo.Transactions(SourceWalletId, CreatedAtUtc DESC)
INCLUDE (Amount, Currency, TransactionType, [Status]);
GO

CREATE NONCLUSTERED INDEX IX_Transactions_DestinationWallet 
ON dbo.Transactions(DestinationWalletId, CreatedAtUtc DESC)
INCLUDE (Amount, Currency, TransactionType, [Status]);
GO

-- 4.5. TABLA: LedgerEntries (Libro mayor contable - Double-entry bookkeeping)
CREATE TABLE dbo.LedgerEntries
(
    Id              BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LedgerEntries PRIMARY KEY CLUSTERED,
    TransactionId   BIGINT NOT NULL,
    WalletId        UNIQUEIDENTIFIER NOT NULL,
    EntryType       VARCHAR(10) NOT NULL CONSTRAINT CK_LedgerEntries_Type CHECK (EntryType IN ('DEBIT', 'CREDIT')),
    Amount          DECIMAL(18,4) NOT NULL CONSTRAINT CK_LedgerEntries_Amount CHECK (Amount > 0.0000),
    BalanceAfter    DECIMAL(18,4) NOT NULL,
    Description     NVARCHAR(200) NOT NULL,
    CreatedAtUtc    DATETIME2(7) NOT NULL CONSTRAINT DF_LedgerEntries_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),

    CONSTRAINT FK_LedgerEntries_Transaction FOREIGN KEY (TransactionId) REFERENCES dbo.Transactions(Id),
    CONSTRAINT FK_LedgerEntries_Wallet FOREIGN KEY (WalletId) REFERENCES dbo.Wallets(Id)
);
GO

-- Covering index para listar movimientos de una billetera rápidamente (paginación)
CREATE NONCLUSTERED INDEX IX_LedgerEntries_Wallet_History
ON dbo.LedgerEntries(WalletId, CreatedAtUtc DESC)
INCLUDE (TransactionId, EntryType, Amount, BalanceAfter, Description);
GO

-- 5. DATOS SEMILLA (Seed Data inicial - 100% Declarativo sin variables de lote)
INSERT INTO dbo.Users (Email, FullName, IsActive)
VALUES 
    (N'carlos.mendoza@fintech.test', N'Carlos Mendoza', 1),
    (N'valeria.rojas@fintech.test', N'Valeria Rojas', 1),
    (N'miguel.angel@fintech.test', N'Miguel Ángel Pérez', 1);
GO

-- Insertar Billeteras vinculadas directamente por Email del Usuario
INSERT INTO dbo.Wallets (Id, UserId, Currency, Balance)
SELECT '11111111-1111-1111-1111-111111111111', u.Id, 'USD', 2500.0000 
FROM dbo.Users u WHERE u.Email = N'carlos.mendoza@fintech.test'
UNION ALL
SELECT '22222222-2222-2222-2222-222222222222', u.Id, 'USD', 750.5000 
FROM dbo.Users u WHERE u.Email = N'valeria.rojas@fintech.test'
UNION ALL
SELECT '33333333-3333-3333-3333-333333333333', u.Id, 'USD', 50.0000 
FROM dbo.Users u WHERE u.Email = N'miguel.angel@fintech.test';
GO

-- Insertar Transacciones Iniciales
INSERT INTO dbo.Transactions (TransactionReference, SourceWalletId, DestinationWalletId, Amount, Currency, TransactionType, [Status], CreatedAtUtc)
VALUES 
    ('INIT-DEP-001', NULL, '11111111-1111-1111-1111-111111111111', 2500.0000, 'USD', 'DEPOSIT', 'COMPLETED', DATEADD(DAY, -2, SYSUTCDATETIME())),
    ('INIT-DEP-002', NULL, '22222222-2222-2222-2222-222222222222', 750.5000, 'USD', 'DEPOSIT', 'COMPLETED', DATEADD(DAY, -1, SYSUTCDATETIME()));
GO

-- Insertar Asientos de Libro Mayor Iniciales vinculados por TransactionReference
INSERT INTO dbo.LedgerEntries (TransactionId, WalletId, EntryType, Amount, BalanceAfter, Description, CreatedAtUtc)
SELECT t.Id, '11111111-1111-1111-1111-111111111111', 'CREDIT', 2500.0000, 2500.0000, N'Depósito inicial de apertura de cuenta', DATEADD(DAY, -2, SYSUTCDATETIME())
FROM dbo.Transactions t WHERE t.TransactionReference = 'INIT-DEP-001'
UNION ALL
SELECT t.Id, '22222222-2222-2222-2222-222222222222', 'CREDIT', 750.5000, 750.5000, N'Depósito inicial por recarga bancaria', DATEADD(DAY, -1, SYSUTCDATETIME())
FROM dbo.Transactions t WHERE t.TransactionReference = 'INIT-DEP-002';
GO

PRINT '=======================================================';
PRINT 'BASE DE DATOS [WalletPaymentDb] INICIALIZADA CON EXITO';
PRINT '=======================================================';
