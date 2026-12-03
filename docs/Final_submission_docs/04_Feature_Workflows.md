# Feature Workflows

This document walks through each feature the way a user experiences it, and then
shows where the code implements that behaviour.

## 1. Sign-up

### What the user sees

`Guest/SignUp.aspx` contains a form with full name, email, password, confirm
password, and a role dropdown. The role options are in lines 100-107:

```aspx
<asp:DropDownList ID="ddlRole" runat="server">
    <asp:ListItem Text="Select your role" Value="" disabled="disabled" Selected="True" />
    <asp:ListItem Text="Fleet Manager" Value="FleetManager" />
    <asp:ListItem Text="Dispatcher" Value="Dispatcher" />
    <asp:ListItem Text="Safety Officer" Value="SafetyOfficer" />
    <asp:ListItem Text="Financial Analyst" Value="FinancialAnalyst" />
    <asp:ListItem Text="Admin" Value="Admin" />
</asp:DropDownList>
```

### What the server does

The button is `btnSignUp` (line 110), wired with `OnClick="btnSignUp_Click"`. The
handler is in `Guest/SignUp.aspx.cs`, lines 21-90.

It performs these checks in order:

1. `Page.IsValid` — the ASP.NET validators must pass.
2. Full name is not empty.
3. Email contains `@` and `.`.
4. Full name and email are at most 150 characters.
5. Password is at least 8 characters.
6. Password and confirm password match.
7. The selected role is in `AllowedRoles`.
8. The email does not already exist.

The allowed roles are declared at lines 12-15:

```csharp
private static readonly string[] AllowedRoles =
{
    "FleetManager", "Dispatcher", "SafetyOfficer", "FinancialAnalyst", "Admin"
};
```

If everything passes, `InsertUser` (lines 105-119) runs:

```sql
INSERT INTO Users (FullName, Email, PasswordHash, Role)
VALUES (@fullName, @email, @passwordHash, @role);
```

The password is not stored in plain text. `PasswordHelper.Hash(password)` creates a
PBKDF2-HMAC-SHA256 hash with a random salt.

### Duplicate email handling

`EmailExists` (lines 92-103) checks first, but there is still a race condition if
two people register at the same moment. The code also catches MySQL error `1062`
(duplicate key) at line 82 and shows the same friendly message.

### Why the role is safe

The dropdown value is checked against `AllowedRoles` on the server. A user cannot
submit `"SuperAdmin"` by editing the HTML; the server rejects it.

## 2. Sign-in

### The flow

`Guest/SignIn.aspx` has email and password fields and a `btnSignIn` button (line
100). The handler is `btnSignIn_Click` in `Guest/SignIn.aspx.cs`, lines 74-127.

Steps:

1. Validate the form.
2. Trim and lower-case the email.
3. Check the password is not empty.
4. Check the lockout cache.
5. Call `TryAuthenticate`.
6. On success, clear the old session, store the user values, and redirect.
7. On failure, register a failed attempt and show a generic error.

### The authentication query

`TryAuthenticate` (lines 133-156):

```sql
SELECT FullName, Role, PasswordHash
FROM Users
WHERE Email = @email
LIMIT 1;
```

The stored hash is passed to `PasswordHelper.Verify` (lines 28-43). That method
reads the iteration count, salt, and expected hash from the stored string, derives
the hash again with the entered password, and compares in constant time.

### What is stored in Session

On success (lines 119-123):

```csharp
Session.Clear();
Session["UserEmail"] = email;
Session["UserFullName"] = fullName;
Session["UserRole"] = role;
Session["Username"] = fullName;
```

`UserRole` is the value used everywhere for authorization.

### Lockout

The sign-in page limits repeated failures (`SignIn.aspx.cs`, lines 13-51):

- `MaxFailedAttempts = 5`.
- `LockoutWindow = 5 minutes`.
- The cache key combines the email and the client IP address.
- After five failures, the email/IP pair is locked for five minutes.
- A successful sign-in clears the failure counter.

The counter lives in `HttpRuntime.Cache`, not in the database. That is enough for a
small application and avoids a database write on every failed attempt.

### Logout

The sidebar logout link is:

```aspx
<a href="../Guest/SignIn.aspx?logout=1" class="menu-item logout">Logout</a>
```

`SignIn.Page_Load` (lines 57-63) sees `logout=1`, calls `Session.Clear()` and
`Session.Abandon()`, and returns. The next request has no role, so protected pages
redirect to sign-in.

### Already signed in

If `Session["UserRole"]` already exists, `Page_Load` redirects the user to their
role home page (lines 65-71). This prevents a signed-in user from seeing the login
form again.

## 3. Forgot password and reset password

### Requesting a reset

`Guest/ForgotPassword.aspx` collects an email. `btnSend_Click`
(`ForgotPassword.aspx.cs`, lines 29-86) does this:

1. Validate the form.
2. Throttle repeated requests.
3. Find the user ID by email.
4. Create a reset token.
5. Build the reset URL.
6. Try to send the email.
7. Always show the same "check your email" message.

The generic message is deliberate. If the page said "no account found", an attacker
could use it to discover which emails are registered.

### Throttling

Lines 16-17 and 114-142:

- `MaxRequests = 3`.
- `ThrottleWindow = 15 minutes`.
- The key combines email and IP.
- When throttled, the handler silently skips the work but still shows the success
  message.

### The token

`PasswordResetHelper.CreateToken` (`Helpers/PasswordResetHelper.cs`, lines 56-90):

1. Generates 32 random bytes.
2. Encodes them as a URL-safe Base64 string.
3. Hashes the raw token with SHA-256.
4. Deletes any unused tokens for the same user.
5. Stores only the hash, the user ID, and an expiry time.

The raw token goes into the email link. The database never stores the raw token, so
a database leak alone cannot be used to reset accounts.

`TokenLifetime` is 30 minutes (line 17).

### Sending the email

`EmailService.TrySend` (`Services/EmailService.cs`, lines 29-73) reads SMTP settings
from either:

1. `App_Data/mail.config` (local, git-ignored, recommended for real credentials).
2. `Web.config` `appSettings` keys (`SmtpHost`, `SmtpPort`, and so on).

If no SMTP host is configured, the send fails. When the request is local,
`ForgotPassword.aspx.cs` shows the reset link directly on the page (lines 63-68) so
the flow can still be tested. The failure is also written to
`App_Data/errors.log` (lines 150-167).

### Resetting the password

`Guest/ResetPassword.aspx` reads the token from the query string
(`ResetPassword.aspx.cs`, line 12). `Page_Load` (lines 15-42) checks the token with
`PasswordResetHelper.IsTokenValid`.

`btnReset_Click` (lines 44-74) then:

1. Validates the new password length.
2. Calls `PasswordResetHelper.ResetPassword`.

`ResetPassword` (`Helpers/PasswordResetHelper.cs`, lines 112-175) runs one
transaction:

```sql
SELECT t.UserId, u.Email
FROM PasswordResetTokens t
INNER JOIN Users u ON u.Id = t.UserId
WHERE t.TokenHash = @hash
  AND t.UsedAt IS NULL
  AND t.ExpiresAt > UTC_TIMESTAMP()
FOR UPDATE;

UPDATE Users SET PasswordHash = @password WHERE Id = @uid;

UPDATE PasswordResetTokens SET UsedAt = UTC_TIMESTAMP() WHERE TokenHash = @hash;

DELETE FROM PasswordResetTokens WHERE UserId = @uid AND UsedAt IS NULL;
```

The transaction makes the token single-use. Even if two requests arrive at the same
time, `FOR UPDATE` and the `UsedAt IS NULL` condition prevent both from succeeding.

## 4. Role-based access and navigation

### The role map

`AuthHelper.RolePages` (`Helpers/AuthHelper.cs`, lines 13-52) defines what each role
can open:

| Role | Allowed page keys |
|---|---|
| `Admin` | dashboard, vehicles, drivers, trips, expenses, maintenance, reports, analytics, settings |
| `FleetManager` | vehicles, maintenance, settings |
| `Dispatcher` | trips, settings |
| `SafetyOfficer` | drivers, settings |
| `FinancialAnalyst` | expenses, settings |

### The URL-to-page-key mapping

`ResolvePageKey` (lines 77-93) maps physical paths to those keys:

| Path ends with | Page key |
|---|---|
| `/Admin/Dashboard.aspx` | `dashboard` |
| `/FleetManager/Vehicles.aspx` | `vehicles` |
| `/SafetyOfficer/Drivers.aspx` | `drivers` |
| `/Dispatcher/Trips.aspx` | `trips` |
| `/FinancialAnalyst/FuelExpenses.aspx` | `expenses` |
| `/FleetManager/Maintenance.aspx` | `maintenance` |
| `/Admin/Reports.aspx` | `reports` |
| `/Admin/Analytics.aspx` | `analytics` |
| `/Admin/Settings.aspx` | `settings` |

### The enforcement point

`EnsureAuthorized` (lines 125-149):

- No role → redirect to `Guest/SignIn.aspx`.
- Role exists but cannot access the page → redirect to the role home page with
  `?denied=1`.
- Otherwise → allow.

`ProtectedPage.OnInit` calls this before the page's own `Page_Load`. That ordering
matters: the page never runs its data queries for an unauthorized user.

### The sidebar

`AdminMaster.ApplySidebarPermissions` (`Admin.Master.cs`, lines 54-103) sets
`Visible` on each navigation link based on `AuthHelper.CanAccessPage`. It also calls
`ResolveUrl` so the `~/` paths work in plain HTML anchors.

The red access-denied banner is filled in `Page_Load` (lines 34-40) when the query
string contains `denied=1`.

## 5. Vehicle management

### What the page does

`FleetManager/Vehicles.aspx` provides:

- Four summary cards: total fleet, on trip, in shop, available.
- Status and type filters.
- A table with view, edit, and delete actions.
- A details modal.
- An add/edit modal.

### Reading and filtering

`LoadVehicles` (`Vehicles.aspx.cs`, lines 40-64) reads all vehicles newest first.
`BindAll` (lines 121-141) applies the selected filters and recalculates the summary
cards from the unfiltered list.

`Filter_Changed` (lines 143-146) runs on dropdown change because both dropdowns
have `AutoPostBack="true"`. `btnClear_Click` (lines 148-153) resets both filters.

### Adding and editing

`btnAddVehicle_Click` (lines 216-226) clears the form, enables `txtReg`, and sets
`ViewState["EditReg"]` to `null`.

`gvVehicles_RowCommand` with `CommandName == "EditVehicle"` (lines 173-191) fills the
form, disables `txtReg`, and stores the original registration number in
`ViewState["EditReg"]`.

`btnSave_Click` (lines 233-310) inserts or updates based on that value. The
registration number is intentionally not editable during an update because it is
the business key used by the other tables.

### Validation

`Vehicles.aspx` uses:

- `rfvReg` line 139 — registration required.
- `rfvName` line 144 — name required.
- `rvLoad` line 164 — load between 1 and 1,000,000 kg.
- `rfvCost` line 174 — cost required.

The server also checks `Page.IsValid` and parses the numbers with `TryParse`.

### Deleting

The delete link has `OnClientClick="return confirm('Delete this vehicle?');"`
(line 98). The server handler catches `MySqlException` when the row is referenced by
another table, so a vehicle with history is not removed.

## 6. Driver management

`SafetyOfficer/Drivers.aspx` shows:

- Initials and full name.
- Licence number and category.
- Licence expiry, with a colour and "days left" text.
- Contact number.
- Safety score out of 100.
- Status.

### Summary values

`BindAll` (`Drivers.aspx.cs`, lines 111-130) calculates:

- Total drivers.
- Drivers on trip.
- On-trip percentage.
- Available drivers.
- Average safety score.

### Expiry helpers

`GetExpiryColor` (lines 359-365) and `GetExpiryText` (lines 367-372) compare the
expiry date with today:

- Expired → red and `EXPIRED`.
- 30 days or fewer → amber and `N days left`.
- Otherwise → normal colour.

### Add, edit, delete

The pattern is the same as Vehicles:

- `btnAddDriver_Click` lines 199-209.
- `gvDrivers_RowCommand` lines 137-192.
- `btnSave_Click` lines 216-305.
- Delete catches a foreign-key error and keeps the row.

### CSV export

`btnExport_Click` (lines 307-321) writes a `drivers.csv` file with all current
drivers. The export is generated from the server-side list, not by reading the HTML
table.

## 7. Trip management

### The lifecycle

```text
Draft ──dispatch──> Dispatched ──complete──> Completed
  │                     │
  │                     └──cancel──> Cancelled
  └──cancel──> Cancelled

Draft ──delete──> (removed)
```

### Creating a draft

`btnNewTrip_Click` (`Dispatcher/Trips.aspx.cs`, lines 326-355) fills the vehicle and
driver dropdowns from MySQL, then opens the modal.

`btnCreate_Click` (lines 362-426) validates the inputs, generates the next
`TR-####` code inside a transaction, and inserts the trip with status `Draft`.

### Dispatching

`gvTrips_RowCommand` handles `CommandName == "Dispatch"` (lines 225-266).

`LoadTripState` (lines 130-164) locks the trip, vehicle, and driver rows with
`FOR UPDATE`. `ValidateAssignment` (lines 166-190) then checks:

- Vehicle is `Available`.
- Driver is `Available`.
- Cargo does not exceed `MaxLoadKg`.
- Licence is not expired.
- Vehicle has no other dispatched trip.
- Driver has no other dispatched trip.

If all checks pass, the transaction updates the trip to `Dispatched`, the vehicle to
`OnTrip`, and the driver to `OnTrip`, then commits.

If a check fails, the transaction rolls back and `lblTripError` shows the reason.

### Completing

The complete button opens a modal (`CommandName == "OpenComplete"`, lines 212-220)
and prefills the planned distance. `btnDoComplete_Click` (lines 433-498) saves:

- `Status = 'Completed'`.
- `ActualKm`.
- `FuelConsumedLiters`.
- `CompletionTime`.

It also returns the vehicle to `Available`, adds the actual kilometres to the
odometer, and returns the driver to `Available`.

### Cancelling

`CommandName == "CancelTrip"` (lines 267-304) allows a draft or dispatched trip to
be cancelled. If it was dispatched, the vehicle and driver are freed only when no
other dispatched trip still uses them.

### Deleting

`CommandName == "DeleteTrip"` (lines 305-315) only deletes a draft:

```sql
DELETE FROM Trips WHERE Id = @id AND Status = 'Draft';
```

## 8. Maintenance management

`FleetManager/Maintenance.aspx` lists maintenance logs and provides a schedule
modal.

### Scheduling

`btnSubmit_Click` (`Maintenance.aspx.cs`, lines 130-227):

1. Checks that all fields are present.
2. Parses the vehicle ID, cost, and dates.
3. Rejects a completion date before the start date.
4. Inserts a log with status `Active`.
5. Sets the vehicle to `InShop`.
6. Commits both changes together.

The vehicle update uses `WHERE Id = @vehicleId AND Status <> 'InShop'` and checks
that exactly one row changed. If the vehicle was already in the shop, the
transaction rolls back.

### Closing

`gvLogs_RowCommand` with `CommandName == "CloseLog"` (lines 239-272):

1. Sets the log to `Closed` and records `EndDate`.
2. Returns the vehicle to `Available` only if no other active log exists for it.

### Deleting

`CommandName == "DeleteLog"` (lines 273-324):

1. Reads the log's vehicle and status with `FOR UPDATE`.
2. Deletes the log.
3. If it was active, counts the remaining active logs.
4. Returns the vehicle to `Available` only when the count is zero.

### Feedback

`ShowToast` (lines 336-352) displays a green success message or a red failure
message by setting the label text, border, background, and text colour.

## 9. Fuel and expense management

`FinancialAnalyst/FuelExpenses.aspx` is a combined ledger.

### The combined query

`LoadLedger` (lines 42-84) uses `UNION ALL`:

- `FuelLogs` rows get a key such as `F12` and category `Fuel`.
- `Expenses` rows get a key such as `E12` and their own category.
- Fuel is inner-joined to `Vehicles` because a fuel log must belong to a vehicle.
- Expenses are left-joined because an expense may be unassigned.
- The result is ordered by `ExpenseDate DESC`.

### The cost calculator

`UpdateCalculator` (lines 139-154) runs when the inspect dropdown changes
(`ddlInspect_Changed`, lines 134-137). It sums:

- Fuel cost for the selected vehicle.
- Other expense cost for the selected vehicle.
- Total cost.

### Logging fuel

`btnSaveFuel_Click` (lines 228-269) validates the vehicle, litres, and cost, then
inserts into `FuelLogs`. It creates a `FinancialAnalyst` notification.

### Recording an expense

`btnSaveExpense_Click` (lines 288-367) inserts into `Expenses` when there is no edit
key. It creates a `FinancialAnalyst` notification.

### Editing and deleting

`gvExpenses_RowCommand` (lines 156-200) uses the `F`/`E` prefix to choose the table.
Fuel rows only allow the total cost to change; other expense rows allow category,
amount, and description.

## 10. Dashboard and analytics

### Dashboard

`Admin/Dashboard.aspx` shows KPI cards and the five most recent trips.

`BindKpis` (`Dashboard.aspx.cs`, lines 23-89) runs separate `COUNT(*)` queries for:

- Vehicles on trip.
- Available vehicles.
- Active maintenance logs.
- Dispatched trips.
- Draft trips.
- Drivers on trip.
- Total fleet.

It then calculates utilisation as `available / total * 100`.

`BindRecentTrips` (lines 91-134) joins `Trips`, `Drivers`, and `Vehicles`, orders by
`CreatedAt DESC`, and takes five rows.

### Analytics

`Admin/Analytics.aspx` loads Chart.js from `Scripts/chart.umd.min.js` (line 13).

`LoadData` (`Analytics.aspx.cs`, lines 21-191) builds three charts:

1. **Trips per day, last 14 days.** Groups `Trips.CreatedAt` with `DATE(...)`, fills
   missing days with zero, and renders a line chart.
2. **Fleet by type.** `GROUP BY Type` and renders a bar chart.
3. **Fleet by status.** `GROUP BY Status`, maps `OnTrip`/`InShop` to display labels,
   and renders a doughnut chart.

The C# code builds JavaScript arrays and writes a `<script>` block into
`litChartData`. The browser executes that script after the page loads.

## 11. Reports

`Admin/Reports.aspx` lists vehicles and lets an administrator analyse one vehicle.

### Per-vehicle analytics

`ShowVehicleAnalytics` (`Reports.aspx.cs`, lines 66-152) runs one query with
correlated subqueries for:

- Completed-trip distance.
- Freight revenue.
- Fuel litres.
- Fuel cost.
- Maintenance cost.
- Other expenses.

It then calculates:

```text
totalCost = fuelCost + maintenanceCost + otherCost
fuelEfficiency = distance / liters
roi = ((revenue - totalCost) / totalCost) * 100
```

If `FreightRevenue` is zero on legacy rows, the code estimates revenue as
`distance * 1.8` (lines 132-135) and labels the card as estimated.

### Fleet CSV

`btnExport_Click` (lines 154-187) writes `Fleet_Report.csv` with registration
number, model, type, status, odometer, and acquisition cost. The `Csv` helper
(lines 189-197) escapes commas, quotes, and line breaks.

## 12. Notifications

### Storage

`NotificationHelper.EnsureSchema` (`Helpers/NotificationHelper.cs`, lines 57-89)
creates the `Notifications` table if it does not exist:

```sql
CREATE TABLE IF NOT EXISTS Notifications (
    Id         INT AUTO_INCREMENT PRIMARY KEY,
    Title      VARCHAR(150) NOT NULL,
    Message    VARCHAR(500) NOT NULL,
    Type       ENUM('Trip','Maintenance','Safety','Expense','System') NOT NULL DEFAULT 'System',
    TargetRole VARCHAR(50) NULL,
    LinkUrl    VARCHAR(255) NULL,
    IsRead     TINYINT(1) NOT NULL DEFAULT 0,
    CreatedAt  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    INDEX idx_Notifications_Read_Created (IsRead, CreatedAt),
    INDEX idx_Notifications_Role (TargetRole)
);
```

### The feed query

`GetFeed` (lines 91-153) uses this logic:

- `Admin` (or no role) sees all notifications.
- Other roles see rows where `TargetRole` is null, empty, or equal to their role.
- Unread rows come first (`ORDER BY IsRead ASC`).
- Within the same read state, newest rows come first (`CreatedAt DESC`).
- At most 15 rows are returned by default.

### Creating notifications

`Add` (lines 155-183) normalises the type and inserts a row. Errors are swallowed,
because a notification failure must never break the main action.

Notifications are created at these points:

| Event | File and method | Target role |
|---|---|---|
| Vehicle added | `Vehicles.aspx.cs`, `btnSave_Click` lines 292-297 | `FleetManager` |
| Driver added | `Drivers.aspx.cs`, `btnSave_Click` lines 287-292 | `SafetyOfficer` |
| Driver suspended | `Drivers.aspx.cs`, `btnSave_Click` lines 257-265 | `SafetyOfficer` |
| Trip created | `Trips.aspx.cs`, `btnCreate_Click` lines 416-421 | `Dispatcher` |
| Trip dispatched | `Trips.aspx.cs`, `gvTrips_RowCommand` lines 262-265 | `Dispatcher` |
| Trip cancelled | `Trips.aspx.cs`, `gvTrips_RowCommand` lines 300-303 | `Dispatcher` |
| Trip completed | `Trips.aspx.cs`, `btnDoComplete_Click` lines 482-487 | `Dispatcher` |
| Fuel logged | `FuelExpenses.aspx.cs`, `btnSaveFuel_Click` lines 259-264 | `FinancialAnalyst` |
| Expense recorded | `FuelExpenses.aspx.cs`, `btnSaveExpense_Click` lines 349-354 | `FinancialAnalyst` |
| Maintenance scheduled | `Maintenance.aspx.cs`, `btnSubmit_Click` lines 218-223 | `FleetManager` |
| Maintenance completed | `Maintenance.aspx.cs`, `gvLogs_RowCommand` lines 265-270 | `FleetManager` |

### Displaying and opening

`AdminMaster.BindNotifications` (`Admin.Master.cs`, lines 105-128):

- Loads the feed.
- Shows the unread badge (`99+` if more than 99).
- Shows the "N new" pill.
- Shows or hides "Mark all as read".
- Binds `rptNotifications`.
- Shows the empty state when there are no rows.

The panel is opened by the inline script in `Admin.Master` (lines 150-180). Clicking
the bell toggles the `active` class. Clicking outside or pressing Escape closes it.

Clicking a notification runs `rptNotifications_ItemCommand` (lines 136-160). It:

1. Marks the notification read.
2. Splits the command argument into ID and URL.
3. Checks that the current role can open the target page.
4. Redirects if allowed.

### Marking all as read

`btnMarkAllRead_Click` (lines 130-134) calls `MarkAllAsRead`. For an Admin, every
unread row is updated. For other roles, only rows visible to that role are updated
(lines 203-224).

### Notification preference

`Admin/Settings.aspx` has a `chkNotifications` checkbox (line 99) and
`chkNotifications_CheckedChanged` (`Settings.aspx.cs`, lines 59-70) saves the
`NotificationsEnabled` value to `Users`. The profile save
(`btnSave_Click`, lines 72-107) also writes it.

At the moment, `NotificationHelper.GetFeed` does not read
`Users.NotificationsEnabled`, so the checkbox stores the preference but does not
suppress the feed. That is a known limitation and a good future improvement.

## 13. Contact form

`Guest/Contact.aspx` collects name, email, company, subject, and message. The
handler is `btnSubmit_Click` (`Contact.aspx.cs`, lines 22-68).

It:

1. Validates the form.
2. Rejects messages longer than 2,000 characters.
3. Ensures the `ContactMessages` table exists (lines 70-93).
4. Inserts the message with parameterized SQL.
5. Truncates name, email, company, and subject to their column limits.
6. Shows the success panel.

The message is stored in MySQL. The application does not send an email from the
contact form.

## 14. Ordering, styling, and shared UI

### Newest first

The application consistently uses descending order:

- `ORDER BY Id DESC` for master records.
- `ORDER BY CreatedAt DESC` for trips and notifications.
- `ORDER BY StartDate DESC` for maintenance.
- `ORDER BY ExpenseDate DESC` for the ledger.

### Shared CSS

`Content/site.css` defines the common classes used across pages:

- `.layout-shell`, `.layout-content`, `.sidebar`, `.navbar` — page frame.
- `.page-header`, `.page-header-actions` — page title row.
- `.btn-primary-sm`, `.btn-ghost`, `.btn-icon`, `.btn-submit` — buttons.
- `.stat-card`, `.stats-grid` — summary cards.
- `.filter-bar`, `.filter-select` — filters.
- `.table-card`, `.table-wrap`, `.badge` — tables and status badges.
- `.modal-overlay`, `.modal-card` — dialogs.
- `.notification-wrapper`, `.notification-panel`, `.notification-panel.active` —
  the bell menu.

`Admin.Master` references the stylesheet with a version query string
(`Content/site.css?v=20261201b`, line 8). Bumping that value forces browsers to
download the new CSS after a styling change.

## 15. End-to-end demonstration flow

A clean demonstration order:

1. Open the public home page (`Guest/Home.aspx`) and show the guest layout.
2. Open `Guest/SignUp.aspx`, create an account, and point out the role dropdown.
3. Sign in at `Guest/SignIn.aspx` and show the redirect to the role home page.
4. Show the sidebar: only the allowed links are visible.
5. Try to open a forbidden URL directly and show the access-denied banner.
6. Open Vehicles: show newest-first ordering, filters, and the summary cards.
7. Add a vehicle, then edit it and show that the registration number is locked.
8. Open Drivers: show expiry colouring, safety score, and CSV export.
9. Open Trips: create a draft, dispatch it, and explain the three-row transaction.
10. Complete the trip and show the odometer increase and freed vehicle/driver.
11. Open Maintenance: schedule a repair, then close it and show the vehicle return
    to `Available`.
12. Open Fuel/Expenses: log fuel, record an expense, and use the cost calculator.
13. Open Analytics: explain the line, bar, and doughnut charts.
14. Open Reports: analyse one vehicle and export the fleet CSV.
15. Open the notification bell and click a notification to show the read state and
    role check.

## 16. One-minute workflow answer

**Suggested viva answer:**

> A user signs up with a role, signs in, and the server stores that role in Session.
> Every protected page inherits `ProtectedPage`, which calls
> `AuthHelper.EnsureAuthorized` before the page runs, so direct URL access is
> blocked even if the sidebar link is hidden. Vehicles, drivers, and maintenance use
> standard CRUD with parameterized SQL. Trips add a workflow: a draft is dispatched
> inside a transaction that checks availability, capacity, licence validity, and
> conflicting trips, then updates the trip, vehicle, and driver together.
> Completion frees the vehicle and driver and adds the actual distance to the
> odometer. Fuel and expenses are combined with `UNION ALL` and identified with
> `F`/`E` keys. Notifications are stored in MySQL, filtered by target role, and
> shown in the master page with an unread badge.
