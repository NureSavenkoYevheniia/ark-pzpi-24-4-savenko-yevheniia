-- 1. Створення бази даних SmartPackCheckDB
IF DB_ID(N'SmartPackCheckDB') IS NULL
BEGIN
    CREATE DATABASE SmartPackCheckDB;
END
GO

USE SmartPackCheckDB;
GO

-- 2. Таблиця користувачів та налаштувань локалізації/одиниць вимірювання
CREATE TABLE dbo.Users (
    Id INT IDENTITY(1,1) CONSTRAINT PK_Users PRIMARY KEY,
    Username NVARCHAR(100) NOT NULL CONSTRAINT UQ_Users_Username UNIQUE,
    PasswordHash NVARCHAR(256) NOT NULL,
    FullName NVARCHAR(150) NOT NULL,
    Role NVARCHAR(20) NOT NULL CONSTRAINT DF_Users_Role DEFAULT N'Operator',
    Language NVARCHAR(5) NOT NULL CONSTRAINT DF_Users_Language DEFAULT N'uk',
    UnitSystem NVARCHAR(15) NOT NULL CONSTRAINT DF_Users_UnitSystem DEFAULT N'metric',
    TimeZone NVARCHAR(64) NOT NULL CONSTRAINT DF_Users_TimeZone DEFAULT N'Europe/Kyiv',
    IsActive BIT NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,
    CreatedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_Users_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Manager', N'Operator')),
    CONSTRAINT CK_Users_Language CHECK (Language IN (N'uk', N'en')),
    CONSTRAINT CK_Users_UnitSystem CHECK (UnitSystem IN (N'metric', N'imperial'))
);
GO

-- 3. Таблиця довідника товарів
CREATE TABLE dbo.Products (
    Id INT IDENTITY(1,1) CONSTRAINT PK_Products PRIMARY KEY,
    Barcode NVARCHAR(50) NOT NULL CONSTRAINT UQ_Products_Barcode UNIQUE,
    Name NVARCHAR(150) NOT NULL,
    ReferenceWeightGrams FLOAT NOT NULL,
    ToleranceGrams FLOAT NOT NULL CONSTRAINT DF_Products_ToleranceGrams DEFAULT 2.0,
    CONSTRAINT CK_Products_ReferenceWeight CHECK (ReferenceWeightGrams >= 0),
    CONSTRAINT CK_Products_Tolerance CHECK (ToleranceGrams >= 0)
);
GO

-- 4. Таблиця замовлень
CREATE TABLE dbo.Orders (
    Id INT IDENTITY(1,1) CONSTRAINT PK_Orders PRIMARY KEY,
    OrderCode NVARCHAR(50) NOT NULL CONSTRAINT UQ_Orders_OrderCode UNIQUE,
    TareWeightGrams FLOAT NOT NULL CONSTRAINT DF_Orders_TareWeightGrams DEFAULT 50.0,
    Status NVARCHAR(30) NOT NULL CONSTRAINT DF_Orders_Status DEFAULT N'Pending',
    CreatedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_Orders_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Orders_TareWeight CHECK (TareWeightGrams >= 0),
    CONSTRAINT CK_Orders_Status CHECK (Status IN (N'Pending', N'Verified', N'Failed'))
);
GO

-- 5. Таблиця складу замовлення (зв'язок Orders та Products)
CREATE TABLE dbo.OrderItems (
    Id INT IDENTITY(1,1) CONSTRAINT PK_OrderItems PRIMARY KEY,
    OrderId INT NOT NULL,
    ProductId INT NOT NULL,
    Quantity INT NOT NULL,
    CONSTRAINT FK_OrderItems_Orders FOREIGN KEY (OrderId)
        REFERENCES dbo.Orders (Id) ON DELETE CASCADE,
    CONSTRAINT FK_OrderItems_Products FOREIGN KEY (ProductId)
        REFERENCES dbo.Products (Id) ON DELETE NO ACTION,
    CONSTRAINT CK_OrderItems_Quantity CHECK (Quantity > 0)
);
GO

-- 6. Таблиця журналу контрольних зважувань та перевірок
CREATE TABLE dbo.WeightChecks (
    Id INT IDENTITY(1,1) CONSTRAINT PK_WeightChecks PRIMARY KEY,
    OrderId INT NOT NULL,
    StationCode NVARCHAR(50) NOT NULL CONSTRAINT DF_WeightChecks_StationCode DEFAULT N'STATION-01',
    ExpectedWeightGrams FLOAT NOT NULL,
    ActualWeightGrams FLOAT NOT NULL,
    AllowedToleranceGrams FLOAT NOT NULL,
    IsSuccess BIT NOT NULL,
    Message NVARCHAR(250) NOT NULL,
    CheckedAtUtc DATETIME2(0) NOT NULL CONSTRAINT DF_WeightChecks_CheckedAtUtc DEFAULT SYSUTCDATETIME(),
    CONSTRAINT FK_WeightChecks_Orders FOREIGN KEY (OrderId)
        REFERENCES dbo.Orders (Id) ON DELETE CASCADE,
    CONSTRAINT CK_WeightChecks_ExpectedWeight CHECK (ExpectedWeightGrams >= 0),
    CONSTRAINT CK_WeightChecks_ActualWeight CHECK (ActualWeightGrams >= 0),
    CONSTRAINT CK_WeightChecks_AllowedTolerance CHECK (AllowedToleranceGrams >= 0)
);
GO

-- Корисні індекси для пошуку за штрих-кодом замовлення та датою перевірки
CREATE INDEX IX_Orders_Status ON dbo.Orders (Status);
CREATE INDEX IX_WeightChecks_OrderId ON dbo.WeightChecks (OrderId);
CREATE INDEX IX_WeightChecks_CheckedAtUtc ON dbo.WeightChecks (CheckedAtUtc);
GO

-- Тестові дані для перевірки таблиць та зв'язків
INSERT INTO dbo.Users (Username, PasswordHash, FullName, Role, Language, UnitSystem, TimeZone, IsActive)
VALUES
    (N'admin', N'HASH_ADMIN_123', N'Адміністратор системи', N'Admin', N'uk', N'metric', N'Europe/Kyiv', 1),
    (N'manager1', N'HASH_MGR_123', N'Олена Коваленко', N'Manager', N'uk', N'metric', N'Europe/Kyiv', 1),
    (N'packer1', N'HASH_OP_123', N'Артем Мельник', N'Operator', N'uk', N'metric', N'Europe/Kyiv', 1);

INSERT INTO dbo.Products (Barcode, Name, ReferenceWeightGrams, ToleranceGrams)
VALUES
    (N'4820000111011', N'Фірмова термокружка 350 мл', 240.0, 3.0),
    (N'4820000111028', N'Блокнот у твердій палітурці A5', 185.0, 2.5),
    (N'4820000111035', N'Набір гелевих ручок (3 шт.)', 45.0, 1.0);

INSERT INTO dbo.Orders (OrderCode, TareWeightGrams, Status)
VALUES
    (N'ORD-1001', 60.0, N'Pending'),
    (N'ORD-1002', 80.0, N'Pending');

INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity)
VALUES
    (1, 1, 1), -- ORD-1001: 1 термокружка (240 г)
    (1, 2, 2), -- ORD-1001: 2 блокноти (2 * 185 = 370 г); разом з тарою 60 г = 670 г
    (2, 3, 4); -- ORD-1002: 4 набори ручок (4 * 45 = 180 г) + тара 80 г = 260 г

INSERT INTO dbo.WeightChecks (OrderId, StationCode, ExpectedWeightGrams, ActualWeightGrams, AllowedToleranceGrams, IsSuccess, Message)
VALUES
    (1, N'STATION-01', 670.0, 670.5, 9.0, 1, N'Комплект відповідає замовленню');
GO

-- Перевірка вмісту таблиць
SELECT * FROM dbo.Users;
SELECT * FROM dbo.Products;
SELECT * FROM dbo.Orders;
SELECT * FROM dbo.OrderItems;
SELECT * FROM dbo.WeightChecks;
GO

USE SmartPackCheckDB;
GO

ALTER TABLE dbo.WeightChecks
ADD OperatorId INT NOT NULL CONSTRAINT DF_WeightChecks_OperatorId DEFAULT 3;
GO

ALTER TABLE dbo.WeightChecks
ADD CONSTRAINT FK_WeightChecks_Users FOREIGN KEY (OperatorId)
    REFERENCES dbo.Users (Id) ON DELETE NO ACTION;
GO
