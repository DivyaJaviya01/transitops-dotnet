# Database Schema and Entity-Relationship Specification
## Project: TransitOps – Smart Transport Operations Platform

**Document Version:** 2.0
**Database Engine:** MySQL 8.0 (InnoDB, utf8mb4)
**Target Platform:** ASP.NET Web Forms (.NET Framework 4.7.2) + `MySql.Data`
**Schema file:** `Database/TransitOps.sql` (single source of truth - this doc explains it)

> v1.0 of this doc said SQLite / SQL Server + Entity Framework Core. That was
> the old Core/MVC plan and is **superseded**. The project is Web Forms +
> MySQL with plain `MySql.Data` access via `Data/DBHelper.cs` (TSEE scope).
> No ORM, no EF, no SQLite.

---

## 1. Entity-Relationship (ER) Diagram

```mermaid
erDiagram
    Users ||--o{ Trips : "operates (audit trail via CreatedBy, TSEE scope)"

    Vehicles ||--o{ Trips : "assigned to"
    Vehicles ||--o{ MaintenanceLogs : "undergoes"
    Vehicles ||--o{ FuelLogs : "consumes"
    Vehicles ||--o{ Expenses : "incurs"
    Vehicles ||--o{ VehicleDocuments : "possesses"

    Drivers ||--o{ Trips : "operates"
    Drivers ||--o{ DriverDocuments : "possesses"

    Trips ||--o{ FuelLogs : "logs fuel"
    Trips ||--o{ Expenses : "incurs expense"

    Users {
        INT Id PK "AUTO_INCREMENT"
        VARCHAR150 FullName "Not Null"
        VARCHAR150 Email UK "Indexed, Not Null"
        VARCHAR255 PasswordHash "Not Null, hashed only"
        ENUM Role "Admin, FleetManager, Dispatcher, SafetyOfficer, FinancialAnalyst"
    }

    Vehicles {
        INT Id PK "AUTO_INCREMENT"
        VARCHAR50 RegistrationNumber UK "Indexed, Not Null"
        VARCHAR100 ModelName "Not Null, UI label = Name"
        ENUM Type "Truck, Van, Sedan"
        DOUBLE MaxLoadKg "Not Null, > 0"
        DOUBLE OdometerKm "Default 0"
        DECIMAL182 AcquisitionCost "Not Null"
        ENUM Status "Available, OnTrip, InShop, Retired"
        VARCHAR100 RegionHub "Not Null"
    }

    Drivers {
        INT Id PK "AUTO_INCREMENT"
        VARCHAR150 FullName "Not Null"
        VARCHAR50 LicenseNumber UK "Indexed, Not Null"
        ENUM LicenseCategory "Class A, Class B, Class C"
        DATE LicenseExpiryDate "Not Null"
        VARCHAR30 ContactNumber "Not Null"
        TINYINT SafetyScore "0-100"
        ENUM Status "Available, OnTrip, OffDuty, Suspended"
    }

    Trips {
        INT Id PK "AUTO_INCREMENT"
        VARCHAR50 TripCode UK "Indexed, Not Null"
        VARCHAR200 SourceLocation "Not Null"
        VARCHAR200 DestinationLocation "Not Null"
        DOUBLE CargoWeightKg "Not Null, > 0"
        DOUBLE PlannedKm "Not Null, > 0"
        DOUBLE ActualKm "Nullable, set on completion"
        INT VehicleId FK "Not Null"
        INT DriverId FK "Not Null"
        ENUM Status "Draft, Dispatched, Completed, Cancelled"
    }

    MaintenanceLogs {
        INT Id PK "AUTO_INCREMENT"
        INT VehicleId FK "Not Null"
        VARCHAR100 ServiceType "Not Null"
        DECIMAL182 Cost "Default 0"
        DATETIME StartDate "Not Null"
        DATETIME EstimatedEndDate "Nullable"
        ENUM Status "Active, Closed"
    }

    FuelLogs {
        INT Id PK "AUTO_INCREMENT"
        INT VehicleId FK "Not Null"
        INT TripId FK "Nullable"
        DOUBLE Liters "Not Null, > 0"
        DECIMAL182 TotalCost "Not Null"
        DATETIME LogDate "Not Null"
    }

    Expenses {
        INT Id PK "AUTO_INCREMENT"
        INT VehicleId FK "Nullable"
        INT TripId FK "Nullable"
        ENUM Category "Toll, Maintenance, Permit, Insurance, Parking, Other"
        DECIMAL182 Amount "Not Null, > 0"
        DATETIME ExpenseDate "Not Null"
    }
```

Readable summary: one `Vehicle` has many `Trips`, `MaintenanceLogs`,
`FuelLogs`, `Expenses`, `VehicleDocuments`. One `Driver` runs many `Trips`
and holds many `DriverDocuments`. One `Trip` can collect many `FuelLogs` /
`Expenses`. Fuel `VehicleId`/`TripId` and expense links are nullable because
fuel/top-ups and tolls also happen outside any trip.

---

## 2. Table Definitions & Constraints (MySQL 8.0)

### 2.1 Table: `Users`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Login account id |
| `FullName` | `VARCHAR(150)` | Not Null | Display name (SignUp field) |
| `Email` | `VARCHAR(150)` | Unique, Indexed, Not Null | Login id (SignIn field) |
| `PasswordHash` | `VARCHAR(255)` | Not Null | Hashed only, never plaintext (SignUp enforces min 6 chars) |
| `Role` | `ENUM` | Not Null | `Admin, FleetManager, Dispatcher, SafetyOfficer, FinancialAnalyst` - drives post-login redirect |
| `CreatedAt` | `DATETIME` | Not Null, Default `CURRENT_TIMESTAMP` | Account creation |

### 2.2 Table: `Vehicles`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Surrogate key (FK target) |
| `RegistrationNumber` | `VARCHAR(50)` | Unique, Indexed, Not Null | Plate, e.g. `MH-12-AB-1234`. Natural identifier, unique but NOT the PK (plates can be re-issued; surrogate `Id` keeps FKs stable) |
| `ModelName` | `VARCHAR(100)` | Not Null | UI label is `Name`, e.g. `Volvo FH16` |
| `Type` | `ENUM('Truck','Van','Sedan')` | Not Null | Matches UI dropdown exactly |
| `MaxLoadKg` | `DOUBLE` | Not Null, `CHECK > 0` | Payload ceiling for dispatch rule 5 |
| `OdometerKm` | `DOUBLE` | Not Null, Default 0, `CHECK >= 0` | Current reading |
| `AcquisitionCost` | `DECIMAL(18,2)` | Not Null, `CHECK >= 0` | Purchase price (ROI reports) |
| `Status` | `ENUM('Available','OnTrip','InShop','Retired')` | Not Null | Lifecycle state, transitions owned by Trips/Maintenance logic |
| `RegionHub` | `VARCHAR(100)` | Not Null, Default `'Mumbai'` | Depot (no UI field yet - defaulted) |
| `Notes` | `VARCHAR(500)` | Nullable | Specs/remarks |
| `CreatedAt` | `DATETIME` | Not Null, Default now | Audit |
| `UpdatedAt` | `DATETIME` | Nullable | Audit |

### 2.3 Table: `Drivers`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Surrogate key |
| `FullName` | `VARCHAR(150)` | Not Null | Legal name |
| `LicenseNumber` | `VARCHAR(50)` | Unique, Indexed, Not Null | Govt. license id |
| `LicenseCategory` | `ENUM('Class A','Class B','Class C')` | Not Null | Matches UI dropdown |
| `LicenseExpiryDate` | `DATE` | Not Null, Indexed | Expiry warnings + dispatch block |
| `ContactNumber` | `VARCHAR(30)` | Not Null | Phone |
| `SafetyScore` | `TINYINT` | Not Null, Default 100, `CHECK 0-100` | Rating |
| `Status` | `ENUM('Available','OnTrip','OffDuty','Suspended')` | Not Null | Availability |
| `CreatedAt` / `UpdatedAt` | `DATETIME` | Created Not Null / Updated Nullable | Audit |

### 2.4 Table: `Trips`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Surrogate key |
| `TripCode` | `VARCHAR(50)` | Unique, Indexed, Not Null | Human code, e.g. `TR-1042` |
| `SourceLocation` / `DestinationLocation` | `VARCHAR(200)` | Not Null | Route |
| `CargoWeightKg` | `DOUBLE` | Not Null, `CHECK > 0` | Validated vs `Vehicles.MaxLoadKg` |
| `PlannedKm` | `DOUBLE` | Not Null, `CHECK > 0` | Estimate |
| `ActualKm` / `FuelConsumedLiters` | `DOUBLE` | Nullable | Filled by Complete modal |
| `VehicleId` | `INT` | FK -> `Vehicles(Id)`, Not Null, Indexed | Assigned vehicle |
| `DriverId` | `INT` | FK -> `Drivers(Id)`, Not Null, Indexed | Assigned driver |
| `Status` | `ENUM('Draft','Dispatched','Completed','Cancelled')` | Not Null, Default `Draft`, Indexed | Workflow state |
| `DepartureTime` / `CompletionTime` | `DATETIME` | Nullable | Set on dispatch / completion |
| `StartOdometerKm` / `EndOdometerKm` | `DOUBLE` | Nullable | Odometer trail |
| `FreightRevenue` | `DECIMAL(18,2)` | Not Null, Default 0 | Billed revenue |
| `Notes` | `VARCHAR(500)` | Nullable | Instructions |
| `CreatedAt` | `DATETIME` | Not Null | Audit |

### 2.5 Table: `MaintenanceLogs`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Work order id |
| `VehicleId` | `INT` | FK -> `Vehicles(Id)`, Not Null, Indexed | Serviced vehicle |
| `ServiceType` | `VARCHAR(100)` | Not Null | Free text, e.g. `Routine Oil Change` (matches UI) |
| `Description` | `VARCHAR(500)` | Not Null, Default `''` | Work detail |
| `Cost` | `DECIMAL(18,2)` | Not Null, Default 0, `CHECK >= 0` | Invoice |
| `StartDate` | `DATETIME` | Not Null | Shop entry |
| `EstimatedEndDate` | `DATETIME` | Nullable | UI estimate field |
| `EndDate` | `DATETIME` | Nullable | Set on Close |
| `Status` | `ENUM('Active','Closed')` | Not Null, Default `Active`, Indexed | `Active` locks vehicle to `InShop` |
| `ServiceVendor` | `VARCHAR(150)` | Nullable | Workshop (no UI field yet) |
| `CreatedAt` | `DATETIME` | Not Null | Audit |

### 2.6 Table: `FuelLogs`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Fuel entry id |
| `VehicleId` | `INT` | FK -> `Vehicles(Id)`, Not Null, Indexed | Refueled vehicle |
| `TripId` | `INT` | FK -> `Trips(Id)`, Nullable, Indexed | Linked trip, if any |
| `Liters` | `DOUBLE` | Not Null, `CHECK > 0` | Quantity |
| `CostPerLiter` | `DECIMAL(18,2)` | Nullable | Optional (UI logs total only) |
| `TotalCost` | `DECIMAL(18,2)` | Not Null, `CHECK >= 0` | Transaction total |
| `OdometerReading` | `DOUBLE` | Nullable | At refuel |
| `LogDate` | `DATETIME` | Not Null | Fueling time |
| `GasStation` | `VARCHAR(150)` | Nullable | Vendor label (UI description uses this) |
| `CreatedAt` | `DATETIME` | Not Null | Audit |

### 2.7 Table: `Expenses`
| Column | Type | Constraints | Description |
|---|---|---|---|
| `Id` | `INT` | PK, `AUTO_INCREMENT` | Expense id |
| `VehicleId` | `INT` | FK -> `Vehicles(Id)`, Nullable, Indexed | Linked vehicle |
| `TripId` | `INT` | FK -> `Trips(Id)`, Nullable, Indexed | Linked trip |
| `Category` | `ENUM('Toll','Maintenance','Permit','Insurance','Parking','Other')` | Not Null | UI dropdown values |
| `Amount` | `DECIMAL(18,2)` | Not Null, `CHECK > 0` | Amount |
| `ExpenseDate` | `DATETIME` | Not Null, Indexed | Incurred date |
| `ReceiptReference` | `VARCHAR(100)` | Nullable | Receipt no. |
| `Description` | `VARCHAR(500)` | Nullable | UI `txtDesc` |
| `CreatedAt` | `DATETIME` | Not Null | Audit |

### 2.8 Table: `VehicleDocuments` / 2.9 `DriverDocuments`
Document metadata only (papers for registration/insurance/fitness and
licenses/medical). No UI yet - reserved for TSEE file-upload scope so the
FK design is complete now: `VehicleDocuments.VehicleId -> Vehicles(Id)`,
`DriverDocuments.DriverId -> Drivers(Id)`, `FilePath` stores the relative
upload path. Sample rows included in seed.

### 2.10 View: `vw_ExpenseLedger`
`UNION ALL` of `FuelLogs` + `Expenses`, newest-first - exactly what
`FinancialAnalyst/FuelExpenses.aspx` renders. Fuel purchases live ONLY in
`FuelLogs`; the Record-Expense modal writes ONLY to `Expenses`. No
duplication by design.

---

## 3. Normalization Notes (3NF)

- **1NF:** all columns atomic (no lists in a cell; document files split to
  document tables, not comma-separated paths on the vehicle row).
- **2NF:** every non-key column depends on the whole PK. Trip route/cargo
  depend on the trip (`Id`), not on the vehicle - so they stay on `Trips`,
  not copied onto `Vehicles`.
- **3NF:** no transitive dependencies. Driver name is NOT stored on `Trips`
  (only `DriverId`); vehicle name is NOT stored on `Trips`/`FuelLogs`
  (only `VehicleId`). Display strings are resolved with `JOIN`s (see
  `vw_ExpenseLedger`). `TotalCost` on `FuelLogs` is a deliberate, documented
  redundancy (money record must survive price edits) - everything else is
  derived at query time.

---

## 4. CRUD Planning Matrix (which page owns which table)

| Page | Tables | Create | Read | Update | Delete | Key validations |
|---|---|---|---|---|---|---|
| `Guest/SignUp.aspx` | `Users` | Yes | - | - | - | Email unique, password min 6, role required |
| `Guest/SignIn.aspx` | `Users` | - | Yes (lookup by email) | - | - | Email format, password required; role redirect |
| `Admin/Dashboard.aspx` | `Vehicles, Trips, Drivers` | - | Aggregates (counts, recent trips) | - | - | Read-only |
| `FleetManager/Vehicles.aspx` | `Vehicles` | Yes | Grid + filters | Yes | Yes | Reg. unique, load > 0 |
| `SafetyOfficer/Drivers.aspx` | `Drivers` | Yes | Grid + status filter | Yes | Yes | License unique, score 0-100, expiry date |
| `Dispatcher/Trips.aspx` | `Trips` + R `Vehicles, Drivers` | Yes (Draft) | Grid | Dispatch/Complete/Cancel | Draft only | Capacity check, Available-only dropdowns, no double booking |
| `FleetManager/Maintenance.aspx` | `MaintenanceLogs` + U `Vehicles.Status` | Yes (Active) | Grid | Close | Yes | Active locks vehicle `InShop`; Close restores `Available` |
| `FinancialAnalyst/FuelExpenses.aspx` | `FuelLogs, Expenses` + R `vw_ExpenseLedger` | Yes (both modals) | Ledger + cost calculator | Yes (expense) | Yes | Liters/amount > 0 |
| `Admin/Reports.aspx, Analytics.aspx` | all | - | Yes | - | - | Read-only |

State transitions enforced in application logic (TSEE `Services/` layer),
backed by the `Status` ENUMs above:
Dispatch `Draft->Dispatched` flips vehicle+driver to `OnTrip`;
Complete restores `Available` + writes odometer/fuel;
Cancel restores `Available`;
Active maintenance locks vehicle to `InShop`.

---

## 5. UI Field <-> DB Column Map (prevents TSEE rewrite pain)

| UI code-behind field | DB column |
|---|---|
| `Vehicle.Name` | `Vehicles.ModelName` |
| `Vehicle.Type` ("Truck"/"Van"/"Sedan") | `Vehicles.Type` (same strings) |
| `Vehicle.Status` / `Driver.Status` / `Trip.Status` | Same-name `Status` ENUMs (same strings, including `"On Trip"` with space) |
| `Vehicle.OdometerKm / MaxLoadKg / AcquisitionCost` | Same-name columns |
| `Driver.LicenseCategory` ("Class A/B/C") | `Drivers.LicenseCategory` (same strings) |
| Trip complete modal `ActualKm / Fuel` | `Trips.ActualKm / Trips.FuelConsumedLiters` |
| Fuel modal liters/cost | `FuelLogs.Liters / FuelLogs.TotalCost` |
| Expense modal amount/category/desc | `Expenses.Amount / Category / Description` |
| Maintenance modal type/cost/dates | `MaintenanceLogs.ServiceType / Cost / StartDate / EstimatedEndDate` |

---

## 6. Import & Verify (MySQL 8.0, MySQL Workbench or mysql client)

```sql
CREATE DATABASE IF NOT EXISTS transitops CHARACTER SET utf8mb4;
USE transitops;
SOURCE Database/TransitOps.sql;   -- path relative to repo root in Workbench
SHOW TABLES;                      -- expect 9 tables + 1 view
SELECT COUNT(*) FROM Vehicles;    -- expect 8
SELECT COUNT(*) FROM Drivers;     -- expect 8
SELECT COUNT(*) FROM Trips;       -- expect 9
SELECT * FROM vw_ExpenseLedger ORDER BY ExpenseDate DESC LIMIT 5;
```

`Web.config` gets its `TransitOpsDB` connection string in the TSEE
connectivity module - CIE-II is design only, no live wiring, and no real
password is ever committed.

---

## 7. Visual Preview (what the tables look like after import)

Seed data below is identical to `Database/TransitOps.sql` - this is what
`SELECT *` returns on a fresh import.

### 7.1 `Users` (5 rows - hashes abbreviated)

| Id | FullName | Email | Role |
|---|---|---|---|
| 1 | Site Administrator | admin@transitops.dev | Admin |
| 2 | Fleet Manager | fleet@transitops.dev | FleetManager |
| 3 | Dispatcher | dispatch@transitops.dev | Dispatcher |
| 4 | Safety Officer | safety@transitops.dev | SafetyOfficer |
| 5 | Finance Analyst | finance@transitops.dev | FinancialAnalyst |

### 7.2 `Vehicles` (8 rows)

| Id | RegistrationNumber | ModelName | Type | MaxLoadKg | OdometerKm | Status | RegionHub |
|---|---|---|---|---|---|---|---|
| 1 | MH-12-AB-1234 | Volvo FH16 | Truck | 25000 | 184320 | Available | Mumbai |
| 2 | MH-12-AB-5678 | Tata Prima 5530 | Truck | 21000 | 142110 | OnTrip | Mumbai |
| 3 | DL-01-CD-9090 | Ashok Leyland 3118 | Truck | 18500 | 231400 | InShop | Delhi |
| 4 | KA-05-EF-1122 | BharatBenz 1214C | Truck | 16000 | 98750 | Available | Bengaluru |
| 5 | GJ-01-RT-3344 | Eicher Pro 2110 | Van | 8000 | 76230 | OnTrip | Ahmedabad |
| 6 | MH-14-GH-5566 | Force Traveller 3350 | Van | 3500 | 112400 | InShop | Pune |
| 7 | TN-09-XY-7788 | Ashok Leyland Dost | Van | 2500 | 65400 | Available | Chennai |
| 8 | RJ-14-ZZ-9900 | Tata Signa 4825 | Truck | 42000 | 312000 | Retired | Jaipur |

### 7.3 `Drivers` (8 rows)

| Id | FullName | LicenseNumber | Category | Expiry | Score | Status |
|---|---|---|---|---|---|---|
| 1 | Rahul Verma | MH-2021-44782 | Class A | 2027-05-24 | 92 | Available |
| 2 | Arun Sharma | DL-2022-11893 | Class A | 2026-11-15 | 88 | OnTrip |
| 3 | Priya Nair | KA-2020-33456 | Class B | 2026-10-01 | 95 | Available |
| 4 | Vikram Singh | RJ-2023-77890 | Class A | 2026-09-01 | 84 | OffDuty |
| 5 | Neha Gupta | GJ-2021-22334 | Class B | 2026-12-12 | 90 | Available |
| 6 | Rajesh Kumar | MH-2019-55667 | Class A | 2026-08-20 | 78 | OnTrip |
| 7 | Sunita Rao | TN-2022-88990 | Class B | 2027-03-05 | 70 | OffDuty |
| 8 | Amit Patel | DL-2020-11223 | Class A | 2026-07-30 | 65 | Suspended |

### 7.4 `Trips` (9 rows - VehicleId/DriverId resolve via the grids above)

| TripCode | Route | CargoKg | PlannedKm | Veh | Drv | Status |
|---|---|---|---|---|---|---|
| TR-1042 | Mumbai -> Pune | 12000 | 148 | 1 | 1 | Completed |
| TR-1043 | Delhi -> Jaipur | 18000 | 265 | 2 | 2 | Completed |
| TR-1044 | Bangalore -> Chennai | 9000 | 342 | 4 | 3 | Completed |
| TR-1045 | Ahmedabad -> Surat | 14000 | 250 | 2 | 2 | Completed |
| TR-1046 | Mumbai -> Goa | 16000 | 580 | 2 | 2 | Completed |
| TR-1047 | Chennai -> Coimbatore | 3000 | 505 | 7 | 5 | Completed |
| TR-1048 | Delhi -> Chandigarh | 11000 | 250 | 1 | 1 | Dispatched |
| TR-1049 | Mumbai -> Nagpur | 15000 | 830 | 8 | 4 | Dispatched |
| TR-1050 | Pune -> Nashik | 7000 | 210 | 5 | 5 | Draft |

### 7.5 `MaintenanceLogs` (3 rows)

| Id | VehicleId | ServiceType | Cost | Status |
|---|---|---|---|---|
| 1 | 3 (DL-01-CD-9090) | Engine Overhaul | 85000.00 | Active |
| 2 | 6 (MH-14-GH-5566) | Brake Inspection | 12500.00 | Active |
| 3 | 1 (MH-12-AB-1234) | Oil Change | 9500.00 | Closed |

### 7.6 `FuelLogs` (6 rows) + `Expenses` (3 rows) = `vw_ExpenseLedger` (9 rows)

| Vehicle | Category | Description | Date | Amount |
|---|---|---|---|---|
| Ashok Leyland Dost (TN-09-XY-7788) | Fuel | Diesel fill - depot | 2026-08-15 | $210 |
| Tata Prima 5530 (MH-12-AB-5678) | Fuel | Diesel fill - highway | 2026-08-14 | $495 |
| Force Traveller (TN-09-IJ-5566) | Fuel | Fuel - city route | 2026-08-12 | $270 |
| BharatBenz 1214C (KA-05-EF-1122) | Fuel | Diesel fill - EHP | 2026-08-11 | $390 |
| Volvo FH16 (MH-12-AB-1234) | Fuel | Diesel fill - Pune depot | 2026-08-10 | $450 |
| Eicher Pro 2110 (GJ-01-RT-3344) | Permit | State entry permit - MP border | 2026-08-09 | $180 |
| Tata Prima 5530 (MH-12-AB-5678) | Fuel | Diesel fill - NH48 | 2026-08-08 | $540 |
| Volvo FH16 (MH-12-AB-1234) | Insurance | Annual insurance renewal | 2026-08-07 | $1200 |
| Tata Prima 5530 (MH-12-AB-5678) | Toll | Toll charges Ahmedabad-Surat | 2026-08-04 | $950 |

### 7.7 Relationship map (text view for the report)

```text
Users (5)
  └── role decides landing page after SignIn (no FK, app-level)

Vehicles (8)
  ├── Trips.VehicleId ............ 9 trips (1,2,4,6,7,8,9 + history reuse on 2)
  ├── MaintenanceLogs.VehicleId ... 3 logs (Active locks 3,6 to InShop)
  ├── FuelLogs.VehicleId .......... 6 fills
  ├── Expenses.VehicleId .......... 3 entries
  └── VehicleDocuments.VehicleId .. 2 papers

Drivers (8)
  ├── Trips.DriverId .............. 9 trips
  └── DriverDocuments.DriverId .... 1 paper

Trips (9)
  ├── FuelLogs.TripId ............. 5 linked fills (1 trip NULL = off-trip top-up)
  └── Expenses.TripId .............. 1 linked toll (others are vehicle-level)
```

