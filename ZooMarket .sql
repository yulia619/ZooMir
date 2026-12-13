-- ZooMir / ЗооМир — восстановительный скрипт для Microsoft SQL Server.
-- Составлен по словарю данных пояснительной записки и SQL-запросам проекта.
-- НЕ является экспортом рабочей базы user62_db. Исходные записи не включены.
-- Выполнять только в новой учебной БД, выбранной в SSMS. Не в рабочей БД.
-- Скрипт не удаляет и не изменяет существующие таблицы или представления.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    THROW 50000, N'Выберите отдельную учебную базу данных в SSMS.', 1;
IF EXISTS (SELECT 1 FROM sys.objects WHERE schema_id = SCHEMA_ID(N'dbo') AND name LIKE N'KURS[_]Zoo[_]%')
    THROW 50001, N'Объекты ЗооМир уже существуют. Используйте отдельную пустую базу.', 1;
BEGIN TRY
BEGIN TRANSACTION;
CREATE TABLE dbo.KURS_Zoo_Roles (
 RoleID INT IDENTITY(1,1) PRIMARY KEY,
 RoleName NVARCHAR(50) NOT NULL UNIQUE
);
CREATE TABLE dbo.KURS_Zoo_Users (
 UserID INT IDENTITY(1,1) PRIMARY KEY,
 RoleID INT NOT NULL REFERENCES dbo.KURS_Zoo_Roles(RoleID),
 FullName NVARCHAR(150) NOT NULL,
 Login NVARCHAR(50) NOT NULL UNIQUE,
 PasswordHash NVARCHAR(255) NOT NULL,
 Phone NVARCHAR(20) NOT NULL,
 Email NVARCHAR(100) NOT NULL UNIQUE,
 DeliveryAddress NVARCHAR(250) NULL,
 RegistrationDate DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
CREATE TABLE dbo.KURS_Zoo_Categories (
 CategoryID INT IDENTITY(1,1) PRIMARY KEY,
 CategoryName NVARCHAR(100) NOT NULL UNIQUE
);
CREATE TABLE dbo.KURS_Zoo_Manufacturers (
 ManufacturerID INT IDENTITY(1,1) PRIMARY KEY,
 ManufacturerName NVARCHAR(100) NOT NULL UNIQUE
);
CREATE TABLE dbo.KURS_Zoo_Suppliers (
 SupplierID INT IDENTITY(1,1) PRIMARY KEY,
 SupplierName NVARCHAR(150) NOT NULL UNIQUE,
 Phone NVARCHAR(20) NOT NULL,
 ContactPerson NVARCHAR(150) NOT NULL
);
CREATE TABLE dbo.KURS_Zoo_Products (
 ProductID INT IDENTITY(1,1) PRIMARY KEY,
 CategoryID INT NOT NULL REFERENCES dbo.KURS_Zoo_Categories(CategoryID),
 ManufacturerID INT NOT NULL REFERENCES dbo.KURS_Zoo_Manufacturers(ManufacturerID),
 SupplierID INT NOT NULL REFERENCES dbo.KURS_Zoo_Suppliers(SupplierID),
 Article NVARCHAR(30) NOT NULL UNIQUE,
 ProductName NVARCHAR(200) NOT NULL,
 Description NVARCHAR(500) NULL,
 AnimalType NVARCHAR(50) NOT NULL,
 Price DECIMAL(10,2) NOT NULL CHECK (Price > 0),
 StockQuantity INT NOT NULL CHECK (StockQuantity >= 0),
 ImagePath NVARCHAR(255) NULL,
 IsActive BIT NOT NULL DEFAULT 1
);
CREATE TABLE dbo.KURS_Zoo_Cart (
 CartID INT IDENTITY(1,1) PRIMARY KEY,
 UserID INT NOT NULL REFERENCES dbo.KURS_Zoo_Users(UserID),
 ProductID INT NOT NULL REFERENCES dbo.KURS_Zoo_Products(ProductID),
 Quantity INT NOT NULL CHECK (Quantity > 0),
 UNIQUE (UserID, ProductID)
);
CREATE TABLE dbo.KURS_Zoo_OrderStatuses (
 StatusID INT IDENTITY(1,1) PRIMARY KEY,
 StatusName NVARCHAR(50) NOT NULL UNIQUE
);
CREATE TABLE dbo.KURS_Zoo_Orders (
 OrderID INT IDENTITY(1,1) PRIMARY KEY,
 UserID INT NOT NULL REFERENCES dbo.KURS_Zoo_Users(UserID),
 StatusID INT NOT NULL REFERENCES dbo.KURS_Zoo_OrderStatuses(StatusID),
 OrderDate DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
 DeliveryAddress NVARCHAR(250) NOT NULL,
 DeliveryMethod NVARCHAR(50) NOT NULL CHECK (DeliveryMethod IN (N'Курьер',N'Самовывоз')),
 PaymentMethod NVARCHAR(50) NOT NULL,
 Comment NVARCHAR(250) NULL,
 CompletedDate DATETIME2 NULL
);
CREATE TABLE dbo.KURS_Zoo_OrderItems (
 OrderItemID INT IDENTITY(1,1) PRIMARY KEY,
 OrderID INT NOT NULL REFERENCES dbo.KURS_Zoo_Orders(OrderID),
 ProductID INT NOT NULL REFERENCES dbo.KURS_Zoo_Products(ProductID),
 Quantity INT NOT NULL CHECK (Quantity > 0),
 UnitPrice DECIMAL(10,2) NOT NULL CHECK (UnitPrice > 0),
 UNIQUE (OrderID, ProductID)
);
EXEC(N'CREATE VIEW dbo.KURS_Zoo_ViewProducts AS
SELECT p.ProductID,p.Article,p.ProductName,p.CategoryID,c.CategoryName,
 p.ManufacturerID,m.ManufacturerName,p.SupplierID,s.SupplierName,
 p.Description,p.AnimalType,p.Price,p.StockQuantity,p.ImagePath,p.IsActive
FROM dbo.KURS_Zoo_Products p
JOIN dbo.KURS_Zoo_Categories c ON c.CategoryID=p.CategoryID
JOIN dbo.KURS_Zoo_Manufacturers m ON m.ManufacturerID=p.ManufacturerID
JOIN dbo.KURS_Zoo_Suppliers s ON s.SupplierID=p.SupplierID;');
EXEC(N'CREATE VIEW dbo.KURS_Zoo_ViewCart AS
SELECT c.CartID,c.UserID,c.ProductID,p.ProductName,c.Quantity,p.Price,
 p.StockQuantity,p.ImagePath,p.IsActive,
 CAST(c.Quantity*p.Price AS DECIMAL(19,2)) AS TotalAmount
FROM dbo.KURS_Zoo_Cart c JOIN dbo.KURS_Zoo_Products p ON p.ProductID=c.ProductID;');
EXEC(N'CREATE VIEW dbo.KURS_Zoo_ViewOrders AS
SELECT o.OrderID,o.UserID,u.FullName,o.StatusID,s.StatusName,o.OrderDate,
 o.CompletedDate,o.DeliveryAddress,o.DeliveryMethod,o.PaymentMethod,o.Comment,
 CAST(COALESCE(a.TotalAmount,0) AS DECIMAL(19,2)) AS TotalAmount
FROM dbo.KURS_Zoo_Orders o
JOIN dbo.KURS_Zoo_Users u ON u.UserID=o.UserID
JOIN dbo.KURS_Zoo_OrderStatuses s ON s.StatusID=o.StatusID
OUTER APPLY (SELECT SUM(CAST(i.Quantity AS DECIMAL(19,0))*i.UnitPrice) AS TotalAmount
 FROM dbo.KURS_Zoo_OrderItems i WHERE i.OrderID=o.OrderID) a;');
INSERT dbo.KURS_Zoo_Roles(RoleName) VALUES (N'Администратор'),(N'Покупатель');
INSERT dbo.KURS_Zoo_OrderStatuses(StatusName) VALUES
 (N'Новый'),(N'В обработке'),(N'Передан в доставку'),(N'Выполнен'),(N'Отменён');
-- Минимальные демонстрационные записи, не исходное наполнение рабочей БД.
INSERT dbo.KURS_Zoo_Categories(CategoryName) VALUES (N'Сухие корма');
INSERT dbo.KURS_Zoo_Manufacturers(ManufacturerName) VALUES (N'Little One'),(N'Purina');
INSERT dbo.KURS_Zoo_Suppliers(SupplierName,Phone,ContactPerson)
 VALUES (N'Учебный поставщик 3',N'+70000000000',N'Учебный контакт');
INSERT dbo.KURS_Zoo_Products(CategoryID,ManufacturerID,SupplierID,Article,ProductName,Description,AnimalType,Price,StockQuantity,ImagePath,IsActive)
SELECT c.CategoryID,m.ManufacturerID,s.SupplierID,N'ZOO004',N'Little One 400 г',N'Учебная демонстрационная запись',N'Грызуны',250.00,40,N'Images/zoo004.jpg',1
FROM dbo.KURS_Zoo_Categories c CROSS JOIN dbo.KURS_Zoo_Manufacturers m CROSS JOIN dbo.KURS_Zoo_Suppliers s
WHERE c.CategoryName=N'Сухие корма' AND m.ManufacturerName=N'Little One' AND s.SupplierName=N'Учебный поставщик 3';
INSERT dbo.KURS_Zoo_Products(CategoryID,ManufacturerID,SupplierID,Article,ProductName,Description,AnimalType,Price,StockQuantity,ImagePath,IsActive)
SELECT c.CategoryID,m.ManufacturerID,s.SupplierID,N'ZOO002',N'Purina One 1,5 кг',N'Учебная демонстрационная запись',N'Кошки',890.00,20,N'Images/zoo002.jpg',1
FROM dbo.KURS_Zoo_Categories c CROSS JOIN dbo.KURS_Zoo_Manufacturers m CROSS JOIN dbo.KURS_Zoo_Suppliers s
WHERE c.CategoryName=N'Сухие корма' AND m.ManufacturerName=N'Purina' AND s.SupplierName=N'Учебный поставщик 3';
COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT > 0 ROLLBACK;
 THROW;
END CATCH;
-- Для создания администратора зарегистрируйте новый учебный аккаунт в приложении,
-- затем владелец учебной базы может назначить ему роль в SSMS:
-- UPDATE dbo.KURS_Zoo_Users SET RoleID = (SELECT RoleID FROM dbo.KURS_Zoo_Roles WHERE RoleName=N'Администратор')
-- WHERE Login = N'ВАШ_НОВЫЙ_УЧЕБНЫЙ_ЛОГИН';
-- Для точного восстановления реального каталога и заказов используйте
-- оригинальный экспорт из SSMS (Generate Scripts: Schema and data).
