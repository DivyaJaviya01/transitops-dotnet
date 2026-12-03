# CRUD Operations and SQL Queries

CRUD stands for **Create, Read, Update, Delete**. These are the four basic things
the application does with data. This document shows how each module performs them,
which C# method runs, and what SQL is sent to MySQL.

The important idea is that TransitOPS does not treat CRUD as four isolated buttons.
Business rules sit on top of CRUD. For example, a trip can only be deleted while it
is still a draft, and a vehicle cannot be marked available while it still has an
active maintenance record.

## 1. The common pattern

Almost every page follows the same five steps:

1. **Read** rows from MySQL with a `SELECT` and a `MySqlDataReader`.
2. **Map** each row into a small C# model class such as `Vehicle` or `Driver`.
3. **Bind** the list to a `GridView` or fill a `DropDownList`.
4. **Change** data with a parameterized `INSERT`, `UPDATE`, or `DELETE`.
5. **Reload** the list so the screen shows the new state.

All connections come from `DBHelper.GetConnection()` in
`TransitOPS_net/Data/DBHelper.cs` (lines 11-21). All user values are passed with
`cmd.Parameters.AddWithValue`, never concatenated into the SQL string.

## 2. Read: loading records

### The standard read method

The Vehicles page uses `LoadVehicles()` in
`TransitOPS_net/FleetManager/Vehicles.aspx.cs` (lines 40-64):

```csharp
const string query =
    "SELECT RegistrationNumber, ModelName AS Name, Type, Status, " +
    "MaxLoadKg, OdometerKm, AcquisitionCost " +
    "FROM Vehicles ORDER BY Id DESC";

using (var conn = DBHelper.GetConnection())
using (var cmd = new MySqlCommand(query, conn))
using (var rdr = cmd.ExecuteReader())
{
    while (rdr.Read())
    {
        list.Add(new Vehicle
        {
            RegistrationNumber = rdr["RegistrationNumber"].ToString(),
            Name = rdr["Name"].ToString(),
            Type = rdr["Type"].ToString(),
            Status = MapVehicleStatus(rdr["Status"].ToString()),
            OdometerKm = Convert.ToDouble(rdr["OdometerKm"]),
            MaxLoadKg = Convert.ToDouble(rdr["MaxLoadKg"]),
            AcquisitionCost = Convert.ToDouble(rdr["AcquisitionCost"])
        });
    }
}
```

Three details are worth noticing:

- `ModelName AS Name` gives the C# model a shorter, friendlier property name.
- `MapVehicleStatus` converts database values `OnTrip` and `InShop` into the
  display labels `On Trip` and `In Shop`.
- `ORDER BY Id DESC` puts the newest row first.

### Where each page reads its data

| Page | Read method | SQL source | Ordering |
|---|---|---|---|
| Vehicles | `LoadVehicles()` lines 40-64 | `Vehicles` | `Id DESC` |
| Drivers | `LoadDrivers()` lines 41-65 | `Drivers` | `Id DESC` |
| Trips | `LoadTrips()` lines 43-76 | `Trips` joined to `Vehicles` and `Drivers` | `CreatedAt DESC` |
| Maintenance | `LoadLogs()` lines 36-67 | `MaintenanceLogs` joined to `Vehicles` | `StartDate DESC` |
| Fuel/Expenses | `LoadLedger()` lines 42-84 | `FuelLogs` joined to `Vehicles`, `UNION ALL` with `Expenses` left-joined to `Vehicles` | `ExpenseDate DESC` |
| Reports | `BindGrid()` lines 29-54 | `Vehicles` | `Id DESC` |
| Analytics | `LoadData()` lines 21-191 | counts and `GROUP BY` queries | — |
| Dashboard | `BindKpis()` lines 23-89 and `BindRecentTrips()` lines 91-134 | counts and latest trips | `CreatedAt DESC LIMIT 5` |

### The Trips read query

Trips stores foreign keys, but the grid must show readable names. The join in
`Dispatcher/Trips.aspx.cs` lines 46-52 solves that:

```sql
SELECT t.TripCode, t.SourceLocation, t.DestinationLocation,
       t.CargoWeightKg, t.PlannedKm, t.ActualKm, t.Status,
       v.ModelName AS VehicleName,
       v.RegistrationNumber AS VehicleReg,
       d.FullName AS DriverName
FROM Trips t
INNER JOIN Vehicles v ON v.Id = t.VehicleId
INNER JOIN Drivers d ON d.Id = t.DriverId
ORDER BY t.CreatedAt DESC;
```

The `Trips` row stores `VehicleId` and `DriverId`. The join turns those numbers
into a vehicle name, registration number, and driver name for display.

## 3. Create: inserting a new row

### Vehicles

The Vehicles page uses one form for both add and edit. The button is
`btnSave` in `FleetManager/Vehicles.aspx` line 178, wired with
`OnClick="btnSave_Click"`. The handler is `btnSave_Click` in
`FleetManager/Vehicles.aspx.cs` (lines 233-310).

The handler first checks `Page.IsValid`, then parses the numeric fields with
`double.TryParse`. It reads `ViewState["EditReg"]` to decide whether this is an
insert or an update:

- `ViewState["EditReg"]` is empty → `INSERT`.
- `ViewState["EditReg"]` has a value → `UPDATE`.

The insert SQL (lines 276-278):

```sql
INSERT INTO Vehicles
    (RegistrationNumber, ModelName, Type, Status, MaxLoadKg, OdometerKm, AcquisitionCost)
VALUES
    (@reg, @name, @type, @status, @load, @odo, @cost);
```

After a successful insert, the handler adds a notification (lines 292-297), clears
the form, closes the modal, and calls `Reload()`.

### Drivers

The Drivers page follows the same add/edit pattern. `btnSave_Click` in
`SafetyOfficer/Drivers.aspx.cs` (lines 216-305) decides between insert and update
using `ViewState["EditLicense"]`. The insert SQL is at lines 271-273:

```sql
INSERT INTO Drivers
    (FullName, LicenseNumber, LicenseCategory, LicenseExpiryDate,
     ContactNumber, SafetyScore, Status)
VALUES
    (@name, @license, @category, @expiry, @contact, @score, @status);
```

The safety score is clamped to 0-100 before saving (line 224). A new driver adds a
`Safety` notification for the `SafetyOfficer` role (lines 287-292).

### Trips

A trip is created from the **+ New Trip** button
(`Dispatcher/Trips.aspx` line 12 → `btnNewTrip_Click`, lines 326-355). That handler
fills the vehicle and driver dropdowns from MySQL and opens the modal.

The **Create** button is `btnCreate` (line 101) and calls `btnCreate_Click`
(lines 362-426). It:

1. Validates the dropdown selections and numeric fields.
2. Starts a transaction.
3. Generates the next trip code with:

```sql
SELECT COALESCE(MAX(CAST(SUBSTRING(TripCode, 4) AS UNSIGNED)), 1050) + 1
FROM Trips
WHERE TripCode LIKE 'TR-%'
FOR UPDATE;
```

4. Inserts the trip with status `Draft` (lines 391-393):

```sql
INSERT INTO Trips
    (TripCode, SourceLocation, DestinationLocation, CargoWeightKg,
     PlannedKm, VehicleId, DriverId, Status)
VALUES
    (@code, @source, @destination, @cargo, @dist, @vehicleId, @driverId, 'Draft');
```

5. Commits, adds a `Trip` notification, closes the modal, and reloads.

The `FOR UPDATE` on the code query prevents two dispatchers from generating the
same trip code at the same time.

### Maintenance

Maintenance is created by `btnSubmit_Click` in
`FleetManager/Maintenance.aspx.cs` (lines 130-227). It validates that every field
is present, that the cost is not negative, and that the estimated completion date
is not before the start date.

It then runs a transaction with two statements:

```sql
INSERT INTO MaintenanceLogs
    (VehicleId, ServiceType, Cost, StartDate, EstimatedEndDate, Status)
VALUES
    (@vehicleId, @type, @cost, @start, @end, 'Active');

UPDATE Vehicles
SET Status = 'InShop'
WHERE Id = @vehicleId AND Status <> 'InShop';
```

Both must succeed. If the vehicle update affects zero rows, the transaction is
rolled back and the modal shows an error. This prevents a maintenance log from
existing without the vehicle being placed in the shop.

### Fuel and other expenses

`FinancialAnalyst/FuelExpenses.aspx.cs` has two create paths.

**Fuel** — `btnSaveFuel_Click` (lines 228-269) inserts into `FuelLogs`:

```sql
INSERT INTO FuelLogs (VehicleId, Liters, TotalCost, LogDate, GasStation)
VALUES (
    (SELECT Id FROM Vehicles WHERE RegistrationNumber = @reg LIMIT 1),
    @liters, @cost, NOW(), 'Manual entry');
```

**Other expense** — `btnSaveExpense_Click` (lines 288-367) inserts into `Expenses`
when `ViewState["EditId"]` is empty:

```sql
INSERT INTO Expenses (VehicleId, Category, Amount, ExpenseDate, Description)
VALUES (
    (SELECT Id FROM Vehicles WHERE RegistrationNumber = @reg LIMIT 1),
    @category, @amount, NOW(), @desc);
```

The subquery converts the registration number chosen in the dropdown into the
numeric `VehicleId` that the table expects.

## 4. Update: changing an existing row

### Vehicles update

The update path is inside `btnSave_Click` (lines 251-272). The registration number
is deliberately **not** updated, because it is the business key used by trips,
fuel logs, expenses, and maintenance records. Changing it would break those links.

```sql
UPDATE Vehicles
SET ModelName = @name,
    Type = @type,
    Status = @status,
    MaxLoadKg = @load,
    OdometerKm = @odo,
    AcquisitionCost = @cost,
    UpdatedAt = NOW()
WHERE RegistrationNumber = @reg;
```

The `@reg` value comes from `ViewState["EditReg"]`, which was captured when the
user clicked Edit. This is safer than trusting the current text box, because the
user might have changed it.

When the user clicks Edit, `gvVehicles_RowCommand` (lines 173-191) fills the form
and sets `txtReg.Enabled = false`. That is why the registration number cannot be
edited in the UI. The `btnAddVehicle_Click` handler sets it back to `true` for a
new vehicle (line 219).

### Drivers update

`btnSave_Click` (lines 236-267) updates the driver row by `LicenseNumber`:

```sql
UPDATE Drivers
SET FullName = @name,
    LicenseCategory = @category,
    ContactNumber = @contact,
    LicenseExpiryDate = @expiry,
    Status = @status,
    SafetyScore = @score,
    UpdatedAt = NOW()
WHERE LicenseNumber = @license;
```

The licence number is disabled during edit (`txtLicense.Enabled = false`, line 163)
for the same reason the vehicle registration is disabled: it identifies the row.

If the new status is `Suspended`, the handler also creates a `Safety` notification
(lines 257-265).

### Trip status updates

Trips are updated through workflow commands rather than a generic edit form. The
commands arrive in `gvTrips_RowCommand` (lines 198-324).

**Dispatch** (lines 225-266) changes three rows in one transaction:

```sql
UPDATE Trips
SET Status = 'Dispatched', DepartureTime = NOW(), StartOdometerKm = @startOdometer
WHERE Id = @id AND Status = 'Draft';

UPDATE Vehicles
SET Status = 'OnTrip'
WHERE Id = @id AND Status = 'Available';

UPDATE Drivers
SET Status = 'OnTrip'
WHERE Id = @id AND Status = 'Available';
```

Before any update, `ValidateAssignment` (lines 166-190) checks:

- The vehicle is `Available`.
- The driver is `Available`.
- Cargo weight does not exceed the vehicle's `MaxLoadKg`.
- The driver's licence has not expired.
- No other dispatched trip already uses the vehicle.
- No other dispatched trip already uses the driver.

**Cancel** (lines 267-304) sets the trip to `Cancelled`. If it was already
dispatched, it also tries to return the vehicle and driver to `Available`, but only
when no other dispatched trip still needs them:

```sql
UPDATE Vehicles
SET Status = 'Available'
WHERE Id = @id AND Status = 'OnTrip'
  AND NOT EXISTS (
      SELECT 1 FROM Trips
      WHERE VehicleId = @id AND Status = 'Dispatched');
```

The same `NOT EXISTS` guard is used for the driver.

**Complete** (lines 433-498) runs one transaction:

```sql
UPDATE Trips
SET Status = 'Completed', ActualKm = @km,
    FuelConsumedLiters = @fuel, CompletionTime = NOW()
WHERE Id = @id AND Status = 'Dispatched';

UPDATE Vehicles
SET Status = 'Available', OdometerKm = OdometerKm + @km
WHERE Id = @id AND Status = 'OnTrip';

UPDATE Drivers
SET Status = 'Available'
WHERE Id = @id AND Status = 'OnTrip';
```

This is why completion is more than a simple status change: it also adds the
actual distance to the vehicle odometer and frees both the vehicle and the driver.

### Maintenance update

Closing a maintenance log is handled by the `CloseLog` command in
`gvLogs_RowCommand` (lines 239-272):

```sql
UPDATE MaintenanceLogs
SET Status = 'Closed', EndDate = NOW()
WHERE Id = @id AND Status = 'Active';

UPDATE Vehicles
SET Status = 'Available'
WHERE Id = (SELECT VehicleId FROM MaintenanceLogs WHERE Id = @id)
  AND Status = 'InShop'
  AND NOT EXISTS (
      SELECT 1 FROM MaintenanceLogs
      WHERE VehicleId = Vehicles.Id AND Status = 'Active' AND Id <> @id);
```

The `NOT EXISTS` clause is the important part. A vehicle can have more than one
maintenance record. It should only become `Available` when the last active record
is closed.

### Expense update

`btnSaveExpense_Click` (lines 301-330) edits two different tables depending on the
composite key:

- Key starts with `F` → `FuelLogs`; only `TotalCost` is editable.
- Key starts with `E` → `Expenses`; category, amount, and description are editable.

```sql
-- Fuel row
UPDATE FuelLogs SET TotalCost = @amount WHERE Id = @id;

-- Expense row
UPDATE Expenses
SET Category = @category, Amount = @amount, Description = @desc
WHERE Id = @id;
```

## 5. Delete: removing a row safely

Delete buttons sit inside GridView rows and pass an identifier through
`CommandArgument`. The browser asks for confirmation with `OnClientClick`, but the
server still performs the real check.

### Vehicles delete

`gvVehicles_RowCommand` with `CommandName == "DeleteVehicle"` (lines 192-208) runs:

```sql
DELETE FROM Vehicles WHERE RegistrationNumber = @reg;
```

The call is wrapped in `try/catch (MySqlException)`. If the vehicle is referenced by
a trip or maintenance record, MySQL rejects the delete. The catch block leaves the
row in place and the page reloads, so the user sees that nothing was removed.

### Drivers delete

`gvDrivers_RowCommand` with `CommandName == "DeleteDriver"` (lines 175-191) runs:

```sql
DELETE FROM Drivers WHERE LicenseNumber = @license;
```

A driver referenced by historical trips cannot be deleted. The exception is caught
and the row remains.

### Trips delete

Only draft trips can be deleted. `gvTrips_RowCommand` with
`CommandName == "DeleteTrip"` (lines 305-315) runs:

```sql
DELETE FROM Trips WHERE Id = @id AND Status = 'Draft';
```

If the status changed between the page load and the click, the `WHERE` clause
matches zero rows and the delete does nothing. This is safer than deleting by `Id`
alone.

### Maintenance delete

The `DeleteLog` command (lines 273-324) first reads the log's `VehicleId` and
`Status` with `FOR UPDATE`, then deletes the row. If the deleted row was `Active`,
it counts the remaining active logs for that vehicle and only sets the vehicle to
`Available` when the count is zero.

### Expense delete

`gvExpenses_RowCommand` with `CommandName == "DeleteExpense"` (lines 177-199) reads
the first character of the composite key and deletes from the correct table:

```sql
-- F key
DELETE FROM FuelLogs WHERE Id = @id;

-- E key
DELETE FROM Expenses WHERE Id = @id;
```

The composite key is necessary because `FuelLogs.Id` and `Expenses.Id` are separate
sequences. Without the `F`/`E` prefix, `Id = 12` could mean two different rows.

## 6. Why the expense ledger uses `UNION ALL`

`LoadLedger()` (lines 42-84) combines two sources into one list:

```sql
SELECT CONCAT('F', f.Id) AS EntryKey, 'Fuel' AS Category, ...
FROM FuelLogs f
INNER JOIN Vehicles v ON v.Id = f.VehicleId

UNION ALL

SELECT CONCAT('E', e.Id) AS EntryKey, e.Category AS Category, ...
FROM Expenses e
LEFT JOIN Vehicles v ON v.Id = e.VehicleId

ORDER BY ExpenseDate DESC;
```

Two design choices matter:

1. **`UNION ALL`, not `UNION`.** `UNION ALL` keeps every row. `UNION` would remove
   duplicate-looking rows, which is wrong for a financial ledger because two
   separate transactions can have the same date and amount.
2. **`LEFT JOIN` for expenses.** An expense may be unassigned to a vehicle. A left
   join keeps the expense and lets the query show `Unassigned` instead of dropping
   the row.

## 7. Filtering

Filtering is done on the server, not by hiding table rows with CSS.

The Vehicles filter dropdowns are in `FleetManager/Vehicles.aspx`:

- `ddlStatus` line 42, `AutoPostBack="true"`, `OnSelectedIndexChanged="Filter_Changed"`.
- `ddlType` line 49, same pattern.
- `btnClear` line 55, `OnClick="btnClear_Click"`.

The handler is `Filter_Changed` (`Vehicles.aspx.cs` lines 143-146). It simply calls
`BindAll()`.

`BindAll()` (lines 121-141) applies LINQ filters:

```csharp
var list = Store;
string status = ddlStatus.SelectedValue;
string type = ddlType.SelectedValue;

if (!string.IsNullOrEmpty(status))
    list = list.Where(v => v.Status == status).ToList();

if (!string.IsNullOrEmpty(type))
    list = list.Where(v => v.Type == type).ToList();

gvVehicles.DataSource = list;
gvVehicles.DataBind();
```

It also updates the four stat cards by counting the **unfiltered** `Store`, so the
summary always describes the whole fleet, not just the filtered view.

Drivers has the same pattern in `SafetyOfficer/Drivers.aspx.cs`:
`Filter_Changed` lines 132-135 and `BindAll()` lines 111-130.

## 8. CSV export

Two pages export CSV: Drivers and Reports.

### Drivers export

`btnExport_Click` in `SafetyOfficer/Drivers.aspx.cs` (lines 307-321):

1. Creates a `StringBuilder`.
2. Writes the header row.
3. Loops over `Store` and writes quoted values.
4. Clears the response.
5. Sets `ContentType = "text/csv"`.
6. Adds `Content-Disposition: attachment;filename=drivers.csv`.
7. Writes the text and calls `Response.End()`.

### Reports export

`btnExport_Click` in `Admin/Reports.aspx.cs` (lines 154-187) queries `Vehicles`
again and writes `Fleet_Report.csv`. It uses a small `Csv` helper (lines 189-197)
to escape values:

```csharp
if (text.Contains(",") || text.Contains("\"") ||
    text.Contains("\n") || text.Contains("\r"))
{
    return "\"" + text.Replace("\"", "\"\"") + "\"";
}
return text;
```

Without this, a value such as `Patel, Rahul` would be split into two spreadsheet
columns, and a value containing a quote would break the file.

## 9. Newest-first ordering

The application consistently shows new records first:

| Table | Ordering | Where |
|---|---|---|
| Vehicles | `ORDER BY Id DESC` | `Vehicles.aspx.cs` line 43 |
| Drivers | `ORDER BY Id DESC` | `Drivers.aspx.cs` line 44 |
| Trips | `ORDER BY t.CreatedAt DESC` | `Trips.aspx.cs` line 52 |
| Maintenance | `ORDER BY m.StartDate DESC` | `Maintenance.aspx.cs` line 43 |
| Expenses ledger | `ORDER BY ExpenseDate DESC` | `FuelExpenses.aspx.cs` line 61 |
| Recent dashboard trips | `ORDER BY t.CreatedAt DESC LIMIT 5` | `Dashboard.aspx.cs` line 103 |

`DESC` means descending: the largest ID or latest date comes first.

## 10. Quick reference: which handler does what

| User action | Markup | C# handler |
|---|---|---|
| Add vehicle | `Vehicles.aspx` line 12 | `btnAddVehicle_Click` (216-226) |
| Save/update vehicle | line 178 | `btnSave_Click` (233-310) |
| View/edit/delete vehicle row | line 62 | `gvVehicles_RowCommand` (155-209) |
| Filter vehicles | lines 42, 49 | `Filter_Changed` (143-146) |
| Clear vehicle filters | line 55 | `btnClear_Click` (148-153) |
| Add driver | `Drivers.aspx` line 13 | `btnAddDriver_Click` (199-209) |
| Save/update driver | line 186 | `btnSave_Click` (216-305) |
| View/edit/delete driver row | line 56 | `gvDrivers_RowCommand` (137-192) |
| Export drivers | line 12 | `btnExport_Click` (307-321) |
| New trip | `Trips.aspx` line 12 | `btnNewTrip_Click` (326-355) |
| Create trip | line 101 | `btnCreate_Click` (362-426) |
| Dispatch/complete/cancel/delete trip | line 19 | `gvTrips_RowCommand` (198-324) |
| Complete trip form | line 127 | `btnDoComplete_Click` (433-498) |
| Schedule maintenance | `Maintenance.aspx` line 115 | `btnSubmit_Click` (130-227) |
| Close/delete maintenance | line 32 | `gvLogs_RowCommand` (229-334) |
| Log fuel | `FuelExpenses.aspx` line 89 | `btnSaveFuel_Click` (228-269) |
| Save expense | line 125 | `btnSaveExpense_Click` (288-367) |
| Edit/delete ledger row | line 33 | `gvExpenses_RowCommand` (156-200) |
| Export fleet report | `Reports.aspx` line 22 | `btnExport_Click` (154-187) |

## 11. One-minute CRUD answer

**Suggested viva answer:**

> Each module reads data with a parameterized `SELECT`, converts every row into a
> C# model object, and binds a `List<T>` to a `GridView`. Create and update use the
> same form; the page stores the original key in `ViewState` to decide between
> `INSERT` and `UPDATE`. Delete passes the row key through `CommandArgument`, asks
> for browser confirmation, and still applies a server-side eligibility condition
> such as `Status = 'Draft'`. Multi-row workflows such as dispatch, completion, and
> maintenance use transactions so related tables change together. All values are
> parameterized to prevent SQL injection.
