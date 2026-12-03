# TransitOPS Database: Tables, Keys, Relationships, Joins, and Normalization

This document describes the database that the TransitOPS code actually uses. It is
not a generic DBMS chapter. Every table, query, and rule below appears in the
project.

The database is MySQL, and the schema name is `transitops`. The connection is
configured in `TransitOPS_net/Web.config` lines 26-28 and opened through
`TransitOPS_net/Data/DBHelper.cs` lines 11-21.

## 1. The tables at a glance

| Table | What it stores | Primary key | Used by |
|---|---|---|---|
| `Users` | Login accounts, full name, email, password hash, role, notification preference | `Id` | Sign-in, sign-up, settings, password reset |
| `Vehicles` | Fleet master records | `Id` | Vehicles page, trips, fuel, expenses, maintenance, reports, analytics, dashboard |
| `Drivers` | Driver and licence records | `Id` | Drivers page, trips, dashboard |
| `Trips` | Delivery and dispatch records | `Id` | Trips page, reports, analytics, dashboard |
| `FuelLogs` | Fuel purchases | `Id` | Expense ledger, reports |
| `Expenses` | Other operational expenses | `Id` | Expense ledger, reports |
| `MaintenanceLogs` | Vehicle maintenance records | `Id` | Maintenance page, dashboard, reports |
| `Notifications` | Persistent role-aware notifications | `Id` | Notification bell |
| `PasswordResetTokens` | Single-use password-reset tokens | `Id` | Forgot/reset password |
| `ContactMessages` | Public contact-form messages | `Id` | Contact page |

The operational fleet tables are `Vehicles`, `Drivers`, `Trips`, `FuelLogs`,
`Expenses`, and `MaintenanceLogs`.

## 2. `Vehicles` — the central master table

`Vehicles` stores one row per vehicle:

| Column | Meaning |
|---|---|
| `Id` | Surrogate primary key used by foreign keys. |
| `RegistrationNumber` | Human-readable business key, for example `MH-12-AB-1234`. |
| `ModelName` | Vehicle model, for example `Volvo FH16`. |
| `Type` | `Truck`, `Van`, or `Sedan`. |
| `Status` | `Available`, `OnTrip`, `InShop`, or `Retired`. |
| `MaxLoadKg` | Maximum cargo capacity in kilograms. |
| `OdometerKm` | Current distance reading. |
| `AcquisitionCost` | Purchase cost. |
| `CreatedAt`, `UpdatedAt` | Audit timestamps. |

The application reads it in `FleetManager/Vehicles.aspx.cs` lines 40-64 and reports
it in `Admin/Reports.aspx.cs` lines 29-54.

### Why it is a master table

`Vehicles` is not a base class or a parent entity in an object-oriented inheritance
sense. It is a **master/reference table**: several transaction tables store its
`Id` as a foreign key.

```text
Vehicles.Id
   |
   +-- Trips.VehicleId
   +-- FuelLogs.VehicleId
   +-- Expenses.VehicleId
   +-- MaintenanceLogs.VehicleId
```

This means one vehicle can have many trips, many fuel records, many expenses, and
many maintenance records over time.

## 3. `Drivers` and trip assignment

`Drivers` stores:

| Column | Meaning |
|---|---|
| `Id` | Surrogate primary key. |
| `FullName` | Driver name. |
| `LicenseNumber` | Business key, for example `MH-2021-44782`. |
| `LicenseCategory` | `Class A`, `Class B`, and so on. |
| `LicenseExpiryDate` | Used by dispatch validation. |
| `ContactNumber` | Phone number. |
| `SafetyScore` | 0-100 score shown on the Drivers page. |
| `Status` | `Available`, `OnTrip`, `OffDuty`, or `Suspended`. |

`Trips.DriverId` points to `Drivers.Id`:

```text
Drivers.Id  1 -------- many  Trips.DriverId
```

The Drivers page reads it in `SafetyOfficer/Drivers.aspx.cs` lines 41-65.

### The join that turns IDs into names

`Dispatcher/Trips.aspx.cs` lines 46-52:

```sql
SELECT t.TripCode,
       t.SourceLocation,
       t.DestinationLocation,
       t.CargoWeightKg,
       t.PlannedKm,
       t.ActualKm,
       t.Status,
       v.ModelName AS VehicleName,
       v.RegistrationNumber AS VehicleReg,
       d.FullName AS DriverName
FROM Trips t
INNER JOIN Vehicles v ON v.Id = t.VehicleId
INNER JOIN Drivers d ON d.Id = t.DriverId
ORDER BY t.CreatedAt DESC;
```

`Trips` stores the foreign keys. The join retrieves the human-readable vehicle and
driver information for the grid.

## 4. `Trips` — the workflow table

A trip belongs to:

- One vehicle through `Trips.VehicleId`.
- One driver through `Trips.DriverId`.

Important columns:

| Column | Meaning |
|---|---|
| `Id` | Primary key. |
| `TripCode` | Business identifier such as `TR-1051`. |
| `VehicleId` | Foreign key to `Vehicles.Id`. |
| `DriverId` | Foreign key to `Drivers.Id`. |
| `SourceLocation`, `DestinationLocation` | Route. |
| `CargoWeightKg` | Load carried by the trip. |
| `PlannedKm`, `ActualKm` | Planned and completed distance. |
| `StartOdometerKm` | Odometer reading when dispatched. |
| `FuelConsumedLiters` | Fuel recorded on completion. |
| `FreightRevenue` | Revenue used by the Reports ROI calculation. |
| `Status` | `Draft`, `Dispatched`, `Completed`, or `Cancelled`. |
| `DepartureTime`, `CompletionTime` | Workflow timestamps. |
| `CreatedAt` | Used for newest-first ordering and the 14-day chart. |

`Trips` is a transaction table. It does not duplicate the whole vehicle or driver
row. It stores the IDs and joins when display data is needed.

### The state query with `FOR UPDATE`

`Dispatcher/Trips.aspx.cs` lines 132-141:

```sql
SELECT t.Id, t.VehicleId, t.DriverId, t.Status, t.CargoWeightKg,
       COALESCE(t.StartOdometerKm, v.OdometerKm) AS StartOdometerKm,
       v.Status AS VehicleStatus, v.MaxLoadKg,
       d.Status AS DriverStatus,
       (d.LicenseExpiryDate > CURDATE()) AS LicenseValid
FROM Trips t
INNER JOIN Vehicles v ON v.Id = t.VehicleId
INNER JOIN Drivers d ON d.Id = t.DriverId
WHERE t.TripCode = @code
FOR UPDATE;
```

This one query gathers everything the dispatch check needs: the trip state, the
vehicle state and capacity, the driver state, and whether the licence is valid.

### The trip code generator

`Dispatcher/Trips.aspx.cs` lines 385-386:

```sql
SELECT COALESCE(MAX(CAST(SUBSTRING(TripCode, 4) AS UNSIGNED)), 1050) + 1
FROM Trips
WHERE TripCode LIKE 'TR-%'
FOR UPDATE;
```

`SUBSTRING(TripCode, 4)` drops the `TR-` prefix, casts the rest to a number, finds
the maximum, and adds one. `FOR UPDATE` prevents two users from generating the same
code at the same time.

## 5. Fuel and expense relationships

`FuelLogs.VehicleId` refers to `Vehicles.Id`.

`Expenses.VehicleId` also refers to `Vehicles.Id`, but an expense may be unassigned.
That is why the expense query uses a `LEFT JOIN`.

```text
Vehicles.Id  1 -------- many  FuelLogs.VehicleId
Vehicles.Id  1 -------- many  Expenses.VehicleId
```

### The fuel query

`FinancialAnalyst/FuelExpenses.aspx.cs` lines 45-52:

```sql
SELECT CONCAT('F', f.Id) AS EntryKey,
       'Fuel' AS Category,
       CONCAT(v.ModelName, ' (', v.RegistrationNumber, ')') AS Vehicle,
       v.RegistrationNumber AS VehicleReg,
       CONCAT('Diesel fill - ', COALESCE(f.GasStation, '')) AS Description,
       f.LogDate AS ExpenseDate,
       f.TotalCost AS Amount
FROM FuelLogs f
INNER JOIN Vehicles v ON v.Id = f.VehicleId;
```

An `INNER JOIN` is correct here because a fuel log must belong to a vehicle.

### The other-expense query

Lines 54-60:

```sql
SELECT CONCAT('E', e.Id) AS EntryKey,
       e.Category AS Category,
       CONCAT(COALESCE(v.ModelName, 'Unassigned'), ' (',
              COALESCE(v.RegistrationNumber, '-'), ')') AS Vehicle,
       COALESCE(v.RegistrationNumber, '') AS VehicleReg,
       COALESCE(e.Description, '-') AS Description,
       e.ExpenseDate AS ExpenseDate,
       e.Amount AS Amount
FROM Expenses e
LEFT JOIN Vehicles v ON v.Id = e.VehicleId;
```

The `LEFT JOIN` keeps an expense even when it has no matching vehicle. `COALESCE`
turns the missing name into `Unassigned` instead of `NULL`.

### Why the keys are `F12` and `E12`

`FuelLogs.Id` and `Expenses.Id` are separate sequences. Both can contain `12`.
The `F`/`E` prefix makes the key unique across the combined ledger and tells the
edit/delete handler which table to use (`FuelExpenses.aspx.cs` lines 180-190 and
304-330).

## 6. Maintenance relationship

`MaintenanceLogs.VehicleId` refers to `Vehicles.Id`.

```text
Vehicles.Id  1 -------- many  MaintenanceLogs.VehicleId
```

The page query is in `FleetManager/Maintenance.aspx.cs` lines 39-43:

```sql
SELECT m.Id, m.VehicleId, v.ModelName AS VehicleName,
       m.ServiceType, m.Cost, m.StartDate,
       m.EstimatedEndDate, m.Status
FROM MaintenanceLogs m
INNER JOIN Vehicles v ON v.Id = m.VehicleId
ORDER BY m.StartDate DESC;
```

`Status` is `Active` or `Closed`. While a log is active, the vehicle is `InShop`.

### The rule that protects the vehicle state

Closing a log (`Maintenance.aspx.cs` lines 253-261) only returns the vehicle to
`Available` when no other active log exists:

```sql
UPDATE Vehicles
SET Status = 'Available'
WHERE Id = (SELECT VehicleId FROM MaintenanceLogs WHERE Id = @id)
  AND Status = 'InShop'
  AND NOT EXISTS (
      SELECT 1 FROM MaintenanceLogs
      WHERE VehicleId = Vehicles.Id AND Status = 'Active' AND Id <> @id);
```

Deleting an active log (`Maintenance.aspx.cs` lines 302-319) does the same check by
counting the remaining active rows first.

## 7. `Users`, roles, and notifications

### `Users`

`Users` stores the account:

| Column | Meaning |
|---|---|
| `Id` | Primary key. |
| `FullName` | Display name. |
| `Email` | Unique login identifier. |
| `PasswordHash` | PBKDF2 hash in `iterations|salt|hash` format. |
| `Role` | `Admin`, `FleetManager`, `Dispatcher`, `SafetyOfficer`, or `FinancialAnalyst`. |
| `NotificationsEnabled` | Preference saved by the Settings page. |
| `CreatedAt`, `UpdatedAt` | Audit timestamps. |

The sign-in query is in `Guest/SignIn.aspx.cs` lines 138-143:

```sql
SELECT FullName, Role, PasswordHash
FROM Users
WHERE Email = @email
LIMIT 1;
```

The role is stored in Session after a successful password check. It is never taken
from the browser.

### `Notifications`

`Notifications` is created by `NotificationHelper.EnsureSchema`
(`Helpers/NotificationHelper.cs` lines 63-75):

```sql
CREATE TABLE IF NOT EXISTS Notifications (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    Title      VARCHAR(150) NOT NULL,
    Message    VARCHAR(500) NOT NULL,
    Type       ENUM('Trip','Maintenance','Safety','Expense','System')
               NOT NULL DEFAULT 'System',
    TargetRole VARCHAR(50) NULL,
    LinkUrl    VARCHAR(255) NULL,
    IsRead     TINYINT(1) NOT NULL DEFAULT 0,
    CreatedAt  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_Notifications_Read_Created (IsRead, CreatedAt),
    INDEX idx_Notifications_Role (TargetRole)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
```

`TargetRole` is role-filtering data, not a strict foreign key to `Users`. A
notification can target a role such as `Dispatcher`, or it can be general when
`TargetRole` is null or empty.

The feed query is built in `NotificationHelper.GetFeed` lines 105-113:

```sql
SELECT Id, Title, Message, Type, LinkUrl, IsRead, CreatedAt
FROM Notifications
WHERE TargetRole IS NULL OR TargetRole = '' OR TargetRole = @role
ORDER BY IsRead ASC, CreatedAt DESC
LIMIT @limit;
```

Unread rows come first (`IsRead ASC` means `0` before `1`), and newer rows come
first within each group.

Admins see every notification. `GetFeed` lines 96-103 build an empty `WHERE` clause
for an Admin or a missing role.

### `PasswordResetTokens`

The table is created in `Helpers/PasswordResetHelper.cs` lines 29-40:

```sql
CREATE TABLE IF NOT EXISTS PasswordResetTokens (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    UserId    INT NOT NULL,
    TokenHash CHAR(64) NOT NULL,
    ExpiresAt DATETIME NOT NULL,
    UsedAt    DATETIME NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_ResetTokens_User
        FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
    UNIQUE KEY uq_ResetTokens_Hash (TokenHash),
    INDEX idx_ResetTokens_User (UserId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
```

`UserId` is a real foreign key. If a user is deleted, the database removes that
user's reset tokens automatically because of `ON DELETE CASCADE`.

Only the SHA-256 hash of the token is stored. The raw token lives in the reset link
that is emailed to the user.

### `ContactMessages`

The table is created in `Guest/Contact.aspx.cs` lines 74-84:

```sql
CREATE TABLE IF NOT EXISTS ContactMessages (
    Id        INT AUTO_INCREMENT PRIMARY KEY,
    FullName  VARCHAR(150) NOT NULL,
    Email     VARCHAR(150) NOT NULL,
    Company   VARCHAR(150) NULL,
    Subject   VARCHAR(100) NULL,
    Message   VARCHAR(2000) NOT NULL,
    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_ContactMessages_Created (CreatedAt)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
```

## 8. Foreign-key map

Use this table when explaining the schema:

| Child table and column | Parent table and column | Meaning |
|---|---|---|
| `Trips.VehicleId` | `Vehicles.Id` | The vehicle assigned to a trip |
| `Trips.DriverId` | `Drivers.Id` | The driver assigned to a trip |
| `FuelLogs.VehicleId` | `Vehicles.Id` | The vehicle that consumed fuel |
| `Expenses.VehicleId` | `Vehicles.Id` | The vehicle related to the expense; may be optional |
| `MaintenanceLogs.VehicleId` | `Vehicles.Id` | The vehicle being maintained |
| `PasswordResetTokens.UserId` | `Users.Id` | The user requesting the reset |

A foreign key stores the primary-key value of a row in another table. For example,
if `Vehicles.Id = 7`, then a row with `Trips.VehicleId = 7` belongs to that vehicle.

### What a foreign key protects

If a vehicle is referenced by a trip, the database can reject a delete of that
vehicle. The Vehicles page catches `MySqlException` around the delete
(`Vehicles.aspx.cs` lines 203-206) and leaves the row in place. The same pattern is
used for drivers (`Drivers.aspx.cs` lines 186-189).

## 9. Joins used by this project

### Inner join

An `INNER JOIN` returns only rows where both tables have a match.

Used for required relationships:

```sql
FROM Trips t
INNER JOIN Vehicles v ON v.Id = t.VehicleId
INNER JOIN Drivers d ON d.Id = t.DriverId
```

If a trip has no matching vehicle or driver, it is not returned. That is acceptable
because a valid trip must have both.

Used in:

- Trips grid (`Trips.aspx.cs` lines 46-52).
- Trip state check (`Trips.aspx.cs` lines 132-141).
- Maintenance grid (`Maintenance.aspx.cs` lines 39-43).
- Fuel part of the ledger (`FuelExpenses.aspx.cs` lines 51-52).
- Dashboard recent trips (`Dashboard.aspx.cs` lines 94-104).

### Left join

A `LEFT JOIN` returns every row from the left table and matching rows from the right
table when they exist.

Used for expenses because an expense may be unassigned:

```sql
FROM Expenses e
LEFT JOIN Vehicles v ON v.Id = e.VehicleId
```

This lets the page display `Unassigned` instead of losing the expense row.

### Correlated subqueries

The Reports page calculates per-vehicle totals with subqueries
(`Admin/Reports.aspx.cs` lines 72-83):

```sql
SELECT
    COALESCE((SELECT SUM(t.ActualKm)
              FROM Trips t
              WHERE t.VehicleId = v.Id
                AND t.Status = 'Completed'), 0) AS Distance,
    COALESCE((SELECT SUM(t.FreightRevenue)
              FROM Trips t
              WHERE t.VehicleId = v.Id
                AND t.Status = 'Completed'), 0) AS Revenue,
    COALESCE((SELECT SUM(f.Liters)
              FROM FuelLogs f
              WHERE f.VehicleId = v.Id), 0) AS Liters,
    COALESCE((SELECT SUM(f.TotalCost)
              FROM FuelLogs f
              WHERE f.VehicleId = v.Id), 0) AS FuelCost,
    COALESCE((SELECT SUM(m.Cost)
              FROM MaintenanceLogs m
              WHERE m.VehicleId = v.Id), 0) AS MaintenanceCost,
    COALESCE((SELECT SUM(ex.Amount)
              FROM Expenses ex
              WHERE ex.VehicleId = v.Id), 0) AS OtherCost
FROM Vehicles v
WHERE v.RegistrationNumber = @reg;
```

The outer query selects one vehicle. Each subquery calculates a related total for
that vehicle. `COALESCE(..., 0)` turns "no rows" into zero, so the page can display
a number instead of `NULL`.

### `UNION ALL`

The Expenses page uses `UNION ALL` to combine `FuelLogs` and `Expenses` into one
ledger (`FuelExpenses.aspx.cs` lines 45-61). It keeps both result sets, even if
values appear similar, because every transaction row is important.

### `GROUP BY`

Analytics uses `GROUP BY` for the charts:

```sql
-- Fleet by type (Analytics.aspx.cs line 90)
SELECT Type, COUNT(*) AS Total
FROM Vehicles
GROUP BY Type
ORDER BY Type;

-- Fleet by status (Analytics.aspx.cs line 143)
SELECT Status, COUNT(*) AS Total
FROM Vehicles
GROUP BY Status
ORDER BY Status;

-- Trips per day, last 14 days (Analytics.aspx.cs lines 45-49)
SELECT DATE(CreatedAt) AS Day, COUNT(*) AS Trips
FROM Trips
WHERE CreatedAt >= DATE_SUB(CURDATE(), INTERVAL 13 DAY)
GROUP BY DATE(CreatedAt);
```

## 10. Normalization as implemented

The schema is organized around separate entities instead of one large repeated
table.

### First normal form (1NF)

Each field stores one logical value:

- Vehicle name is in `Vehicles.ModelName`.
- Driver name is in `Drivers.FullName`.
- A trip stores one `VehicleId` and one `DriverId`.

The design does not store comma-separated vehicle IDs or driver IDs inside a trip
field.

### Second normal form (2NF)

The main tables use a single-column primary key such as `Id`. Non-key attributes
describe the row identified by that key. For example, `Vehicles.MaxLoadKg` describes
the vehicle identified by `Vehicles.Id`.

There are no composite primary keys in the operational tables, so there is no
partial dependency to remove.

### Third normal form (3NF)

Vehicle details are not repeated in every trip row. A trip stores `VehicleId`, and
vehicle details stay in `Vehicles`. Driver details stay in `Drivers`.

This avoids update anomalies. If a vehicle model name changes, it is updated once in
`Vehicles` rather than in every historical trip row.

### Controlled denormalization

The application creates display-only values during queries:

```sql
CONCAT(v.ModelName, ' (', v.RegistrationNumber, ')') AS Vehicle
```

This is not duplicate storage. It is a calculated presentation value that exists
only in the query result.

The Reports page also calculates totals and ROI from related tables. Those values
are not stored as permanent duplicates.

## 11. Generalization and specialization

There is no database table inheritance and no generalized parent entity such as
`TransportAsset` in the current schema.

The closest pattern is:

- `Vehicles` acts as the shared fleet master table.
- `Trips`, `FuelLogs`, `Expenses`, and `MaintenanceLogs` are specialized transaction
  tables related to vehicles through foreign keys.

This is better described as a **master-detail relationship**, not table inheritance.

The application does use role generalization in authorization logic. Instead of a
separate algorithm for every role, `AuthHelper` stores one role-to-page map
(`Helpers/AuthHelper.cs` lines 13-52):

```csharp
Dictionary<string, HashSet<string>> RolePages
```

The same authorization algorithm works for every role and its permitted page set.
That is application-level generalization, not database-table inheritance.

## 12. Keys and constraints

### Primary keys

`Id` is the normal surrogate primary key for the operational tables. It uniquely
identifies a row and is used by foreign keys.

`TripCode`, `RegistrationNumber`, and `LicenseNumber` are business identifiers used
by the UI. They are readable, but workflow queries use the numeric `Id` where
possible because it is the stable row identity.

### Foreign keys

Foreign keys maintain referential integrity between child and parent rows. Deleting
a referenced vehicle or driver may fail instead of leaving an orphaned trip.

`PasswordResetTokens.UserId` is the clearest explicit example because its
`CREATE TABLE` includes the constraint:

```sql
CONSTRAINT fk_ResetTokens_User
FOREIGN KEY (UserId) REFERENCES Users (Id)
ON DELETE CASCADE
```

### Check and application constraints

Some rules are implemented in application code because they depend on workflow
state:

- Only draft trips can be deleted (`Trips.aspx.cs` line 308).
- Only draft trips can be dispatched (`Trips.aspx.cs` line 227).
- A dispatched trip must have an available vehicle and driver
  (`Trips.aspx.cs` lines 168-169).
- Cargo cannot exceed vehicle capacity (`Trips.aspx.cs` line 170).
- A driver's licence must not be expired (`Trips.aspx.cs` line 171).
- A vehicle or driver cannot have another dispatched trip
  (`Trips.aspx.cs` lines 173-187).
- A maintenance vehicle cannot become available while another active maintenance
  record exists (`Maintenance.aspx.cs` lines 253-261).
- Vehicle load must be between 1 and 1,000,000 kg
  (`Vehicles.aspx` line 164).

These rules are in C# because they need to read current state and, in several cases,
lock rows before deciding. A database `CHECK` constraint cannot express "no other
dispatched trip for this vehicle" cleanly.

## 13. Indexes

The `Notifications` table creates two indexes:

```sql
INDEX idx_Notifications_Read_Created (IsRead, CreatedAt),
INDEX idx_Notifications_Role (TargetRole)
```

They support the two common feed operations:

- Filter by unread state and order by newest first.
- Filter by target role.

`PasswordResetTokens` has:

```sql
UNIQUE KEY uq_ResetTokens_Hash (TokenHash),
INDEX idx_ResetTokens_User (UserId)
```

The unique key makes token lookup fast and prevents duplicate hashes. The user index
supports deleting a user's outstanding tokens.

`ContactMessages` has `INDEX idx_ContactMessages_Created (CreatedAt)` for
newest-first listing.

Primary keys and foreign-key columns are also important indexing candidates because
they are used in joins and lookups.

## 14. Transactions and ACID

The trip dispatch, trip completion, trip cancellation, and maintenance workflows use
database transactions.

| ACID property | How this project implements it |
|---|---|
| **Atomicity** | Trip, vehicle, and driver updates commit together. If one fails, the transaction rolls back. |
| **Consistency** | Workflow rules prevent invalid status combinations, such as a dispatched trip with an available vehicle. |
| **Isolation** | `FOR UPDATE` locks the selected rows so concurrent requests cannot pass the same availability check. |
| **Durability** | After `COMMIT`, MySQL persists the changes. |

### A concrete example

If a trip is marked `Dispatched` but the vehicle update fails, the transaction does
not commit the trip update alone. The result is rolled back, preventing the system
from showing a dispatched trip with an available vehicle.

The same idea protects maintenance: a log cannot be inserted without the vehicle
becoming `InShop`.

## 15. Where each important query lives

| Query | File | Lines |
|---|---|---|
| Sign-in user lookup | `Guest/SignIn.aspx.cs` | 138-143 |
| Vehicle list | `FleetManager/Vehicles.aspx.cs` | 43 |
| Vehicle insert/update | `FleetManager/Vehicles.aspx.cs` | 253-289 |
| Driver list | `SafetyOfficer/Drivers.aspx.cs` | 44 |
| Driver insert/update | `SafetyOfficer/Drivers.aspx.cs` | 238-284 |
| Trip list with joins | `Dispatcher/Trips.aspx.cs` | 46-52 |
| Trip state with `FOR UPDATE` | `Dispatcher/Trips.aspx.cs` | 132-141 |
| Trip code generation | `Dispatcher/Trips.aspx.cs` | 385-386 |
| Trip insert | `Dispatcher/Trips.aspx.cs` | 391-393 |
| Trip dispatch updates | `Dispatcher/Trips.aspx.cs` | 237-259 |
| Trip cancel updates | `Dispatcher/Trips.aspx.cs` | 271-296 |
| Trip completion updates | `Dispatcher/Trips.aspx.cs` | 451-477 |
| Maintenance list | `FleetManager/Maintenance.aspx.cs` | 39-43 |
| Maintenance insert | `FleetManager/Maintenance.aspx.cs` | 176-178 |
| Maintenance close | `FleetManager/Maintenance.aspx.cs` | 241-261 |
| Fuel/expense ledger | `FinancialAnalyst/FuelExpenses.aspx.cs` | 45-61 |
| Fuel insert | `FinancialAnalyst/FuelExpenses.aspx.cs` | 241-243 |
| Expense insert/update | `FinancialAnalyst/FuelExpenses.aspx.cs` | 309-346 |
| Report subqueries | `Admin/Reports.aspx.cs` | 72-83 |
| Analytics counts and groups | `Admin/Analytics.aspx.cs` | 25-28, 45-49, 90, 143 |
| Dashboard counts | `Admin/Dashboard.aspx.cs` | 33-80 |
| Recent trips | `Admin/Dashboard.aspx.cs` | 94-104 |
| Notification feed | `Helpers/NotificationHelper.cs` | 105-113 |
| Notification insert | `Helpers/NotificationHelper.cs` | 164-166 |
| Reset token creation | `Helpers/PasswordResetHelper.cs` | 71-86 |
| Reset password transaction | `Helpers/PasswordResetHelper.cs` | 126-171 |
| Contact insert | `Guest/Contact.aspx.cs` | 43-45 |

## 16. Common viva follow-ups

### "Why use a surrogate key if `RegistrationNumber` is unique?"

A surrogate integer key is stable and compact. It is used by foreign keys, joins,
and indexes. The registration number is still unique and is used as the business key
in the UI and in some `WHERE` clauses, but it is not the physical identity of the
row.

### "Why is `TargetRole` not a foreign key?"

A notification can be general (visible to everyone) or targeted to a role name. It
is not tied to one user row. Making it a foreign key to a roles table would be a
reasonable future improvement, but the current schema keeps it as a simple string.

### "Why are some tables created at runtime?"

`Notifications`, `PasswordResetTokens`, and `ContactMessages` use
`CREATE TABLE IF NOT EXISTS` so the application can start on a fresh database
without a separate migration step. The main fleet tables are expected to exist
already. In a production system, a proper migration tool would manage all schema
changes.

### "What is the difference between `UNION` and `UNION ALL`?"

`UNION` removes duplicate rows. `UNION ALL` keeps every row. The expense ledger uses
`UNION ALL` because two separate transactions with the same date and amount are
still two real transactions.

### "Why does the expense ledger need a composite key?"

Because `FuelLogs.Id` and `Expenses.Id` are separate sequences. Without the `F`/`E`
prefix, `Id = 12` could refer to a fuel row or an expense row. The prefix makes the
key unique and tells the handler which table to update or delete.

### "What is the most important constraint in this schema?"

Referential integrity. `Trips.VehicleId`, `Trips.DriverId`,
`FuelLogs.VehicleId`, `Expenses.VehicleId`, and `MaintenanceLogs.VehicleId` keep
transaction rows connected to real master rows. Combined with the application's
workflow checks, this prevents orphaned or contradictory data.

## 17. One-minute database answer

**Suggested answer:**

> TransitOPS uses a normalized relational schema in MySQL. `Vehicles` and `Drivers`
> are master tables, while `Trips`, `FuelLogs`, `Expenses`, and `MaintenanceLogs`
> are transaction tables. They store foreign keys such as `VehicleId` and `DriverId`
> that reference `Vehicles.Id` and `Drivers.Id`. The application uses inner joins
> when related rows are required, left joins when an optional relationship must
> still be displayed, correlated subqueries for per-vehicle report totals, and
> `UNION ALL` to combine fuel and other expenses into one ledger. Transactions and
> `FOR UPDATE` protect multi-row workflows such as dispatch, completion, and
> maintenance, so the trip, vehicle, and driver states cannot contradict each other.
