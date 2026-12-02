-- =====================================================================
-- TransitOps : Smart Transport Operations Platform
-- MySQL 8.0 schema + seed data
-- Engine : InnoDB, Charset : utf8mb4
-- Target : ASP.NET Web Forms (.NET Framework 4.7.2) + MySql.Data
-- Source of truth : docs/05_Database_Schema_and_ERD.md
--
-- Fresh import (MySQL Workbench or mysql client):
--   CREATE DATABASE IF NOT EXISTS transitops CHARACTER SET utf8mb4;
--   USE transitops;
--   SOURCE Database/TransitOps.sql;
-- Re-running this file on an existing `transitops` database is safe:
-- tables are dropped child-first and recreated.
-- =====================================================================

CREATE DATABASE IF NOT EXISTS transitops CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE transitops;

SET FOREIGN_KEY_CHECKS = 0;
DROP TABLE IF EXISTS ContactMessages;
DROP TABLE IF EXISTS PasswordResetTokens;
DROP TABLE IF EXISTS Notifications;
DROP TABLE IF EXISTS DriverDocuments;
DROP TABLE IF EXISTS VehicleDocuments;
DROP TABLE IF EXISTS Expenses;
DROP TABLE IF EXISTS FuelLogs;
DROP TABLE IF EXISTS MaintenanceLogs;
DROP TABLE IF EXISTS Trips;
DROP TABLE IF EXISTS Drivers;
DROP TABLE IF EXISTS Vehicles;
DROP TABLE IF EXISTS Users;
DROP VIEW IF EXISTS vw_ExpenseLedger;
SET FOREIGN_KEY_CHECKS = 1;

-- =====================================================================
-- 1. Users : login accounts created via Guest/SignUp.aspx
--    Role drives post-login redirect in Guest/SignIn.aspx.cs
-- =====================================================================
CREATE TABLE Users (
    Id           INT AUTO_INCREMENT PRIMARY KEY,
    FullName     VARCHAR(150) NOT NULL,
    Email        VARCHAR(150) NOT NULL,
    PasswordHash VARCHAR(255) NOT NULL COMMENT 'PBKDF2 hash only - SignUp requires 8+ chars, never stores plaintext',
    Role                 ENUM('Admin','FleetManager','Dispatcher','SafetyOfficer','FinancialAnalyst') NOT NULL,
    NotificationsEnabled TINYINT(1) NOT NULL DEFAULT 1,
    CreatedAt            DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uq_Users_Email UNIQUE (Email),
    INDEX idx_Users_Role (Role)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 1b. PasswordResetTokens : Guest/ForgotPassword.aspx issues, Guest/
--     ResetPassword.aspx redeems. Only the SHA-256 hash of the token is
--     stored; tokens are single-use and expire after 30 minutes.
-- =====================================================================
CREATE TABLE PasswordResetTokens (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    UserId    INT NOT NULL,
    TokenHash CHAR(64) NOT NULL,
    ExpiresAt DATETIME NOT NULL,
    UsedAt    DATETIME NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_ResetTokens_User FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
    UNIQUE KEY uq_ResetTokens_Hash (TokenHash),
    INDEX idx_ResetTokens_User (UserId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 2. Vehicles : master registry, FleetManager/Vehicles.aspx (CRUD)
--    UI field "Name" maps to ModelName below.
--    Type enum matches the UI dropdown: Truck / Van / Sedan.
-- =====================================================================
CREATE TABLE Vehicles (
    Id                 INT AUTO_INCREMENT PRIMARY KEY,
    RegistrationNumber VARCHAR(50) NOT NULL COMMENT 'Official plate, e.g. MH-12-AB-1234',
    ModelName          VARCHAR(100) NOT NULL COMMENT 'UI label: Name, e.g. Volvo FH16',
    Type               ENUM('Truck','Van','Sedan') NOT NULL DEFAULT 'Truck',
    MaxLoadKg          DOUBLE NOT NULL COMMENT 'Payload ceiling for dispatch validation',
    OdometerKm         DOUBLE NOT NULL DEFAULT 0,
    AcquisitionCost    DECIMAL(18,2) NOT NULL DEFAULT 0,
    Status             ENUM('Available','OnTrip','InShop','Retired') NOT NULL DEFAULT 'Available',
    RegionHub          VARCHAR(100) NOT NULL DEFAULT 'Mumbai',
    Notes              VARCHAR(500) NULL,
    CreatedAt          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt          DATETIME NULL DEFAULT NULL,
    CONSTRAINT uq_Vehicles_Reg UNIQUE (RegistrationNumber),
    CONSTRAINT chk_Vehicles_Load CHECK (MaxLoadKg > 0),
    CONSTRAINT chk_Vehicles_Odo CHECK (OdometerKm >= 0),
    CONSTRAINT chk_Vehicles_Cost CHECK (AcquisitionCost >= 0),
    INDEX idx_Vehicles_Status (Status),
    INDEX idx_Vehicles_Type (Type)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 3. Drivers : SafetyOfficer/Drivers.aspx (CRUD)
--    LicenseCategory strings match the UI dropdown: Class A / B / C.
-- =====================================================================
CREATE TABLE Drivers (
    Id                INT AUTO_INCREMENT PRIMARY KEY,
    FullName          VARCHAR(150) NOT NULL,
    LicenseNumber     VARCHAR(50) NOT NULL COMMENT 'Government license ID, e.g. MH-2021-44782',
    LicenseCategory   ENUM('Class A','Class B','Class C') NOT NULL DEFAULT 'Class A',
    LicenseExpiryDate DATE NOT NULL COMMENT 'Expiry warnings + dispatch block use this',
    ContactNumber     VARCHAR(30) NOT NULL,
    SafetyScore       TINYINT NOT NULL DEFAULT 100 COMMENT '0-100 driver rating',
    Status            ENUM('Available','OnTrip','OffDuty','Suspended') NOT NULL DEFAULT 'Available',
    CreatedAt         DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt         DATETIME NULL DEFAULT NULL,
    CONSTRAINT uq_Drivers_License UNIQUE (LicenseNumber),
    CONSTRAINT chk_Drivers_Score CHECK (SafetyScore >= 0 AND SafetyScore <= 100),
    INDEX idx_Drivers_Status (Status),
    INDEX idx_Drivers_Expiry (LicenseExpiryDate)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 4. Trips : Dispatcher/Trips.aspx (CRUD + Draft->Dispatched->
--    Completed/Cancelled workflow). ActualKm/FuelConsumedLiters are
--    filled by the "Complete Delivery" modal.
-- =====================================================================
CREATE TABLE Trips (
    Id                 INT AUTO_INCREMENT PRIMARY KEY,
    TripCode           VARCHAR(50) NOT NULL COMMENT 'Human code, e.g. TR-1042',
    SourceLocation     VARCHAR(200) NOT NULL,
    DestinationLocation VARCHAR(200) NOT NULL,
    CargoWeightKg      DOUBLE NOT NULL,
    PlannedKm          DOUBLE NOT NULL,
    ActualKm           DOUBLE NULL COMMENT 'Filled on completion',
    FuelConsumedLiters DOUBLE NULL COMMENT 'Filled on completion (fuel modal)',
    VehicleId          INT NOT NULL,
    DriverId           INT NOT NULL,
    Status             ENUM('Draft','Dispatched','Completed','Cancelled') NOT NULL DEFAULT 'Draft',
    DepartureTime      DATETIME NULL COMMENT 'Set on dispatch',
    CompletionTime     DATETIME NULL COMMENT 'Set on completion',
    StartOdometerKm    DOUBLE NULL,
    EndOdometerKm      DOUBLE NULL,
    FreightRevenue     DECIMAL(18,2) NOT NULL DEFAULT 0,
    Notes              VARCHAR(500) NULL,
    CreatedAt          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT uq_Trips_Code UNIQUE (TripCode),
    CONSTRAINT chk_Trips_Cargo CHECK (CargoWeightKg > 0),
    CONSTRAINT chk_Trips_Planned CHECK (PlannedKm > 0),
    CONSTRAINT fk_Trips_Vehicle FOREIGN KEY (VehicleId) REFERENCES Vehicles (Id),
    CONSTRAINT fk_Trips_Driver FOREIGN KEY (DriverId) REFERENCES Drivers (Id),
    INDEX idx_Trips_Vehicle (VehicleId),
    INDEX idx_Trips_Driver (DriverId),
    INDEX idx_Trips_Status (Status)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 5. MaintenanceLogs : FleetManager/Maintenance.aspx
--    Active = vehicle locked to InShop; Closed = vehicle back to Available.
-- =====================================================================
CREATE TABLE MaintenanceLogs (
    Id                   INT AUTO_INCREMENT PRIMARY KEY,
    VehicleId            INT NOT NULL,
    ServiceType          VARCHAR(100) NOT NULL COMMENT 'e.g. Routine Oil Change, Brake Inspection',
    Description          VARCHAR(500) NOT NULL DEFAULT '',
    Cost                 DECIMAL(18,2) NOT NULL DEFAULT 0,
    StartDate            DATETIME NOT NULL,
    EstimatedEndDate     DATETIME NULL COMMENT 'UI field: Estimated Completion Date',
    EndDate              DATETIME NULL COMMENT 'Filled when Closed',
    Status               ENUM('Active','Closed') NOT NULL DEFAULT 'Active',
    ServiceVendor        VARCHAR(150) NULL,
    CreatedAt            DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT chk_Maintenance_Cost CHECK (Cost >= 0),
    CONSTRAINT fk_Maintenance_Vehicle FOREIGN KEY (VehicleId) REFERENCES Vehicles (Id),
    INDEX idx_Maintenance_Vehicle (VehicleId),
    INDEX idx_Maintenance_Status (Status)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 6. FuelLogs : written by the "Log Fuel Purchase" modal on
--    FinancialAnalyst/FuelExpenses.aspx. TripId links fuel used
--    during a completed trip.
-- =====================================================================
CREATE TABLE FuelLogs (
    Id              INT AUTO_INCREMENT PRIMARY KEY,
    VehicleId       INT NOT NULL,
    TripId          INT NULL,
    Liters          DOUBLE NOT NULL,
    CostPerLiter    DECIMAL(18,2) NULL COMMENT 'Optional - UI logs total only',
    TotalCost       DECIMAL(18,2) NOT NULL,
    OdometerReading DOUBLE NULL,
    LogDate         DATETIME NOT NULL,
    GasStation      VARCHAR(150) NULL,
    CreatedAt       DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT chk_Fuel_Liters CHECK (Liters > 0),
    CONSTRAINT chk_Fuel_Total CHECK (TotalCost >= 0),
    CONSTRAINT fk_Fuel_Vehicle FOREIGN KEY (VehicleId) REFERENCES Vehicles (Id),
    CONSTRAINT fk_Fuel_Trip FOREIGN KEY (TripId) REFERENCES Trips (Id),
    INDEX idx_Fuel_Vehicle (VehicleId),
    INDEX idx_Fuel_Trip (TripId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 7. Expenses : written by the "Record Expense" modal.
--    Fuel purchases live in FuelLogs (no duplication); the ledger
--    grid the UI shows is vw_ExpenseLedger below (UNION of both).
-- =====================================================================
CREATE TABLE Expenses (
    Id               INT AUTO_INCREMENT PRIMARY KEY,
    VehicleId        INT NULL,
    TripId           INT NULL,
    Category         ENUM('Toll','Maintenance','Permit','Insurance','Parking','Other') NOT NULL,
    Amount           DECIMAL(18,2) NOT NULL,
    ExpenseDate      DATETIME NOT NULL,
    ReceiptReference VARCHAR(100) NULL,
    Description      VARCHAR(500) NULL,
    CreatedAt        DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT chk_Expenses_Amount CHECK (Amount > 0),
    CONSTRAINT fk_Expenses_Vehicle FOREIGN KEY (VehicleId) REFERENCES Vehicles (Id),
    CONSTRAINT fk_Expenses_Trip FOREIGN KEY (TripId) REFERENCES Trips (Id),
    INDEX idx_Expenses_Vehicle (VehicleId),
    INDEX idx_Expenses_Trip (TripId),
    INDEX idx_Expenses_Date (ExpenseDate)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 7b. ContactMessages : public Guest/Contact.aspx inquiries.
--     Created automatically by the page if the DB already exists.
-- =====================================================================
CREATE TABLE ContactMessages (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    FullName  VARCHAR(150) NOT NULL,
    Email     VARCHAR(150) NOT NULL,
    Company   VARCHAR(150) NULL,
    Subject   VARCHAR(100) NULL,
    Message   VARCHAR(2000) NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_ContactMessages_Created (CreatedAt)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 8-9. Document tables : registration/insurance/fitness papers.
--    No UI yet (TSEE scope) - schema reserved so FK design is complete.
-- =====================================================================
CREATE TABLE VehicleDocuments (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    VehicleId  INT NOT NULL,
    Title      VARCHAR(150) NOT NULL,
    DocumentType VARCHAR(100) NOT NULL COMMENT 'e.g. Registration, Insurance, Fitness',
    FilePath   VARCHAR(500) NOT NULL COMMENT 'Relative path under upload folder',
    ExpiryDate DATETIME NULL,
    UploadedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_VDoc_Vehicle FOREIGN KEY (VehicleId) REFERENCES Vehicles (Id),
    INDEX idx_VDoc_Vehicle (VehicleId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE DriverDocuments (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    DriverId   INT NOT NULL,
    Title      VARCHAR(150) NOT NULL,
    DocumentType VARCHAR(100) NOT NULL COMMENT 'e.g. DrivingLicense, MedicalCertificate',
    FilePath   VARCHAR(500) NOT NULL,
    UploadedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_DDoc_Driver FOREIGN KEY (DriverId) REFERENCES Drivers (Id),
    INDEX idx_DDoc_Driver (DriverId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 10. Notifications : persistent navbar alert feed (Admin.Master)
-- =====================================================================
CREATE TABLE Notifications (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    Title      VARCHAR(150) NOT NULL,
    Message    VARCHAR(500) NOT NULL,
    Type       ENUM('Trip','Maintenance','Safety','Expense','System') NOT NULL DEFAULT 'System',
    TargetRole VARCHAR(50) NULL COMMENT 'NULL = visible to all authenticated roles',
    LinkUrl    VARCHAR(255) NULL,
    IsRead     TINYINT(1) NOT NULL DEFAULT 0,
    CreatedAt  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_Notifications_Read_Created (IsRead, CreatedAt),
    INDEX idx_Notifications_Role (TargetRole)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =====================================================================
-- 10. vw_ExpenseLedger : exactly what FinancialAnalyst/FuelExpenses.aspx
--     renders - fuel + general expenses newest-first, per vehicle.
-- =====================================================================
CREATE OR REPLACE VIEW vw_ExpenseLedger AS
SELECT f.Id AS EntryId, 'Fuel' AS Category,
       CONCAT(v.ModelName, ' (', v.RegistrationNumber, ')') AS Vehicle,
       v.RegistrationNumber AS VehicleReg,
       CONCAT('Diesel fill - ', f.GasStation) AS Description,
       f.LogDate AS ExpenseDate, f.TotalCost AS Amount
FROM FuelLogs f JOIN Vehicles v ON v.Id = f.VehicleId
UNION ALL
SELECT e.Id AS EntryId, e.Category AS Category,
       CONCAT(v.ModelName, ' (', v.RegistrationNumber, ')') AS Vehicle,
       v.RegistrationNumber AS VehicleReg,
       e.Description AS Description,
       e.ExpenseDate AS ExpenseDate, e.Amount AS Amount
FROM Expenses e LEFT JOIN Vehicles v ON v.Id = e.VehicleId;

-- =====================================================================
-- SEED DATA - mirrors the static mock data already shown in the UI
-- Ids are explicit so FK references stay stable on fresh import.
-- =====================================================================

-- Users : one per role. All five passwords are 'TransitOps@2026!'
-- Hashes are PBKDF2-SHA256, stored as "iterations|base64(salt)|base64(hash)"
-- and are produced/verified by Helpers/PasswordHelper.cs. Never store plaintext.
INSERT INTO Users (Id, FullName, Email, PasswordHash, Role) VALUES
(1, 'Site Administrator', 'admin@transitops.dev',   '10000|iv1cxAfIh7k/58glECJBeA==|pg2M72OQFrUiHCi55T9gRfQsPvM=', 'Admin'),
(2, 'Fleet Manager',      'fleet@transitops.dev',   '10000|oUDZEAZPhy1AzyMNt5uauw==|G8zksU1gek1MvjKrEDaFckifxwQ=', 'FleetManager'),
(3, 'Dispatcher',         'dispatch@transitops.dev','10000|OrdHzTBVdTEl5yB0xyKFag==|mtgoAMDn2+U1FnjkMCa9szcA9kM=', 'Dispatcher'),
(4, 'Safety Officer',     'safety@transitops.dev',  '10000|3bcNDVrXpILKM/RsU7YRdQ==|kM1QOx39ei6iZD3/4olTtR7cmuk=', 'SafetyOfficer'),
(5, 'Finance Analyst',    'finance@transitops.dev', '10000|16BPwa0jETC2wOk3ck+yEA==|wQ8Aq2Gep7V3ljsGy49x8i7FD7M=', 'FinancialAnalyst');

-- Vehicles : same 8 rows as FleetManager/Vehicles.aspx seed
INSERT INTO Vehicles (Id, RegistrationNumber, ModelName, Type, MaxLoadKg, OdometerKm, AcquisitionCost, Status, RegionHub) VALUES
(1, 'MH-12-AB-1234', 'Volvo FH16',        'Truck', 25000, 184320, 4500000.00, 'Available', 'Mumbai'),
(2, 'MH-12-AB-5678', 'Tata Prima 5530',   'Truck', 21000, 142110, 3800000.00, 'OnTrip',    'Mumbai'),
(3, 'DL-01-CD-9090', 'Ashok Leyland 3118','Truck', 18500, 231400, 2950000.00, 'InShop',    'Delhi'),
(4, 'KA-05-EF-1122', 'BharatBenz 1214C',  'Truck', 16000,  98750, 3200000.00, 'Available', 'Bengaluru'),
(5, 'GJ-01-RT-3344', 'Eicher Pro 2110',   'Van',    8000,  76230, 1450000.00, 'OnTrip',    'Ahmedabad'),
(6, 'MH-14-GH-5566', 'Force Traveller 3350','Van',  3500, 112400, 1200000.00, 'InShop',    'Pune'),
(7, 'TN-09-XY-7788', 'Ashok Leyland Dost','Van',    2500,  65400,  850000.00, 'Available', 'Chennai'),
(8, 'RJ-14-ZZ-9900', 'Tata Signa 4825',   'Truck', 42000, 312000, 5100000.00, 'Retired',   'Jaipur');

-- Drivers : same 8 rows as SafetyOfficer/Drivers.aspx seed
INSERT INTO Drivers (Id, FullName, LicenseNumber, LicenseCategory, LicenseExpiryDate, ContactNumber, SafetyScore, Status) VALUES
(1, 'Rahul Verma',  'MH-2021-44782', 'Class A', '2027-05-24', '+91-98765-11111', 92, 'Available'),
(2, 'Arun Sharma',  'DL-2022-11893', 'Class A', '2026-11-15', '+91-98765-22222', 88, 'OnTrip'),
(3, 'Priya Nair',   'KA-2020-33456', 'Class B', '2026-10-01', '+91-98765-33333', 95, 'Available'),
(4, 'Vikram Singh', 'RJ-2023-77890', 'Class A', '2026-09-01', '+91-98765-44444', 84, 'OffDuty'),
(5, 'Neha Gupta',   'GJ-2021-22334', 'Class B', '2026-12-12', '+91-98765-55555', 90, 'Available'),
(6, 'Rajesh Kumar', 'MH-2019-55667', 'Class A', '2026-08-20', '+91-98765-66666', 78, 'OnTrip'),
(7, 'Sunita Rao',   'TN-2022-88990', 'Class B', '2027-03-05', '+91-98765-77777', 70, 'OffDuty'),
(8, 'Amit Patel',   'DL-2020-11223', 'Class A', '2026-07-30', '+91-98765-88888', 65, 'Suspended');

-- Trips : same 9 rows as Dispatcher/Trips.aspx seed
INSERT INTO Trips (Id, TripCode, SourceLocation, DestinationLocation, CargoWeightKg, PlannedKm, ActualKm, FuelConsumedLiters, VehicleId, DriverId, Status, DepartureTime, CompletionTime, FreightRevenue) VALUES
(1, 'TR-1042', 'Mumbai',    'Pune',      12000, 148, 148,  90, 1, 1, 'Completed',  '2026-08-01 08:00:00', '2026-08-01 14:30:00', 18500.00),
(2, 'TR-1043', 'Delhi',     'Jaipur',    18000, 265, 265, 150, 2, 2, 'Completed',  '2026-08-02 06:00:00', '2026-08-02 13:00:00', 32000.00),
(3, 'TR-1044', 'Bangalore', 'Chennai',    9000, 342, 342, 120, 4, 3, 'Completed',  '2026-08-03 07:00:00', '2026-08-03 15:00:00', 28000.00),
(4, 'TR-1045', 'Ahmedabad', 'Surat',     14000, 250, 250, 110, 2, 2, 'Completed',  '2026-08-04 09:00:00', '2026-08-04 14:00:00', 22000.00),
(5, 'TR-1046', 'Mumbai',    'Goa',       16000, 580, 580, 260, 2, 2, 'Completed',  '2026-08-05 05:00:00', '2026-08-05 20:00:00', 45000.00),
(6, 'TR-1047', 'Chennai',   'Coimbatore', 3000, 505, 505, 140, 7, 5, 'Completed',  '2026-08-06 06:30:00', '2026-08-06 18:00:00', 24000.00),
(7, 'TR-1048', 'Delhi',     'Chandigarh',11000, 250, NULL, NULL, 1, 1, 'Dispatched','2026-10-01 07:00:00', NULL, 0.00),
(8, 'TR-1049', 'Mumbai',    'Nagpur',    15000, 830, NULL, NULL, 8, 4, 'Dispatched','2026-10-02 06:00:00', NULL, 0.00),
(9, 'TR-1050', 'Pune',      'Nashik',     7000, 210, NULL, NULL, 5, 5, 'Draft',      NULL, NULL, 0.00);

-- NOTE: seed rows 7-9 intentionally mirror live UI states (Dispatched/Draft).
-- Seed trips 2,4,5 reuse Vehicle 2 / Driver 2 across Completed trips (history
-- allows reuse); only one ACTIVE trip per vehicle/driver is enforced by app
-- validation (business rule: no double booking), not by a DB constraint.

-- MaintenanceLogs : vehicles 3 and 6 are InShop, matching Vehicles seed
INSERT INTO MaintenanceLogs (Id, VehicleId, ServiceType, Description, Cost, StartDate, EstimatedEndDate, EndDate, Status, ServiceVendor) VALUES
(1, 3, 'Engine Overhaul', 'Engine overhaul - Ashok Leyland 3118, Delhi workshop', 85000.00, '2026-09-28 09:00:00', '2026-10-08 18:00:00', NULL, 'Active', 'Delhi Authorized Service'),
(2, 6, 'Brake Inspection', 'Brake pad replacement - Force Traveller 3350', 12500.00, '2026-10-01 10:00:00', '2026-10-05 18:00:00', NULL, 'Active', 'Pune Auto Works'),
(3, 1, 'Oil Change', 'Routine oil change - Volvo FH16 (history)', 9500.00, '2026-07-10 09:00:00', '2026-07-10 17:00:00', '2026-07-10 16:30:00', 'Closed', 'Mumbai Fleet Care');

-- FuelLogs : fuel rows behind the FinancialAnalyst/FuelExpenses.aspx ledger
INSERT INTO FuelLogs (Id, VehicleId, TripId, Liters, CostPerLiter, TotalCost, OdometerReading, LogDate, GasStation) VALUES
(1, 2, 5, 260, 2.08,  540.00, 141800, '2026-08-08 10:00:00', 'NH48'),
(2, 1, 1,  90, 5.00,  450.00, 184100, '2026-08-10 09:00:00', 'Pune depot'),
(3, 4, 3, 120, 3.25,  390.00,  98500, '2026-08-11 11:00:00', 'EHP'),
(4, 7, 6, 140, 1.93,  270.00,  65200, '2026-08-12 08:30:00', 'city route'),
(5, 2, NULL, 240, 2.06, 495.00, 142000, '2026-08-14 10:00:00', 'highway'),
(6, 7, NULL, 110, 1.91, 210.00,  65300, '2026-08-15 09:00:00', 'depot');

-- Expenses : non-fuel rows behind the same ledger (fuel modal never writes here)
INSERT INTO Expenses (Id, VehicleId, TripId, Category, Amount, ExpenseDate, ReceiptReference, Description) VALUES
(1, 1, NULL, 'Insurance', 1200.00, '2026-08-07 10:00:00', 'INS-2026-0801', 'Annual insurance renewal'),
(2, 5, NULL, 'Permit',     180.00, '2026-08-09 12:00:00', 'PRM-MP-2210',   'State entry permit - MP border'),
(3, 2, 4,    'Toll',       950.00, '2026-08-04 14:30:00', 'TOLL-NH48-09',  'Toll charges Ahmedabad-Surat run');

-- Sample documents (schema reserved for TSEE file-upload scope)
INSERT INTO VehicleDocuments (Id, VehicleId, Title, DocumentType, FilePath, ExpiryDate) VALUES
(1, 1, 'Volvo FH16 Registration', 'Registration', 'uploads/vehicles/1/registration.pdf', '2028-03-31 00:00:00'),
(2, 1, 'Volvo FH16 Insurance',    'Insurance',    'uploads/vehicles/1/insurance.pdf',    '2027-08-06 00:00:00');
INSERT INTO DriverDocuments (Id, DriverId, Title, DocumentType, FilePath) VALUES
(1, 1, 'Rahul Verma License', 'DrivingLicense', 'uploads/drivers/1/license.pdf');

-- Sample notifications matching seed data
INSERT INTO Notifications (Id, Title, Message, Type, TargetRole, LinkUrl, IsRead, CreatedAt) VALUES
(1, 'Trip Dispatched',        'TR-1048 (Delhi -> Chandigarh) assigned to Volvo FH16 and Rahul Verma.', 'Trip',        'Dispatcher',   '~/Dispatcher/Trips.aspx',          0, DATE_SUB(NOW(), INTERVAL 12 MINUTE)),
(2, 'Maintenance Active',     'Ashok Leyland 3118 (DL-01-CD-9090) is In Shop for Engine Overhaul.',      'Maintenance', 'FleetManager', '~/FleetManager/Maintenance.aspx',  0, DATE_SUB(NOW(), INTERVAL 45 MINUTE)),
(3, 'Driver Compliance Alert','Amit Patel (DL-2020-11223) is marked Suspended and license needs review.','Safety',      'SafetyOfficer','~/SafetyOfficer/Drivers.aspx',     0, DATE_SUB(NOW(), INTERVAL 2 HOUR)),
(4, 'Draft Trip Pending',     'TR-1050 (Pune -> Nashik) is in Draft status awaiting dispatch.',         'Trip',        'Dispatcher',   '~/Dispatcher/Trips.aspx',          1, DATE_SUB(NOW(), INTERVAL 1 DAY));

-- Keep AUTO_INCREMENT counters past the explicit seed Ids
ALTER TABLE Users             AUTO_INCREMENT = 100;
ALTER TABLE Vehicles          AUTO_INCREMENT = 100;
ALTER TABLE Drivers           AUTO_INCREMENT = 100;
ALTER TABLE Trips             AUTO_INCREMENT = 100;
ALTER TABLE MaintenanceLogs   AUTO_INCREMENT = 100;
ALTER TABLE FuelLogs          AUTO_INCREMENT = 100;
ALTER TABLE Expenses          AUTO_INCREMENT = 100;
ALTER TABLE VehicleDocuments  AUTO_INCREMENT = 100;
ALTER TABLE DriverDocuments   AUTO_INCREMENT = 100;
ALTER TABLE Notifications     AUTO_INCREMENT = 100;

-- Quick verification after import:
-- SHOW TABLES;
-- SELECT COUNT(*) FROM Vehicles;  -- expect 8
-- SELECT COUNT(*) FROM Drivers;   -- expect 8
-- SELECT COUNT(*) FROM Trips;     -- expect 9
-- SELECT * FROM vw_ExpenseLedger ORDER BY ExpenseDate DESC LIMIT 5;
