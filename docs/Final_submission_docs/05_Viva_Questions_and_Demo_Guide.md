# Viva Questions and Demonstration Guide

This document gives ready-to-say answers and a demonstration order. Each answer
includes a file reference so you can prove the point in the code.

## Part A — Short answers

### 1. What is TransitOPS?

**Answer:** TransitOPS is a role-based fleet-management web application built with
ASP.NET Web Forms, C#, and MySQL on .NET Framework 4.7.2. It manages vehicles,
drivers, trips, fuel, expenses, maintenance, reports, analytics, and notifications.

**Where to look:** `README.md` in the project root and
`docs/Final_submission_docs/README.md`.

### 2. Why did you choose ASP.NET Web Forms?

**Answer:** Web Forms gives server controls, event-driven postbacks, master pages,
and built-in validators. That suits an internal business application where the
screens are forms and tables, and where the team wants to write most logic in C#
rather than JavaScript.

**Where to look:** `FleetManager/Vehicles.aspx` shows the server-control style:
`GridView`, `DropDownList`, `Button`, `RequiredFieldValidator`, and
`RangeValidator`.

### 3. What is the role of a master page?

**Answer:** A master page holds the layout shared by many pages. `Admin.Master` has
the sidebar, navbar, user name, notification bell, and a content placeholder.
`Site.Master` has the public marketing layout. A page only supplies its own content
inside `ContentPlaceHolder1`.

**Where to look:** `Admin.Master` lines 15-122 and `Site.Master` lines 15-55.

### 4. How does the application connect to MySQL?

**Answer:** `DBHelper.GetConnection()` reads the `TransitOpsDB` connection string
from `Web.config`, creates a `MySqlConnection`, opens it, and returns it. Every
caller wraps the connection, command, and reader in `using` blocks.

**Where to look:** `Data/DBHelper.cs` lines 11-21 and `Web.config` lines 26-28.

### 5. How did you prevent SQL injection?

**Answer:** Every user-controlled value is passed as a parameter, for example
`cmd.Parameters.AddWithValue("@reg", reg)`. The application does not concatenate
form values into SQL strings. Only fixed SQL structure is built in C#.

**Where to look:** `FleetManager/Vehicles.aspx.cs` lines 276-290,
`Dispatcher/Trips.aspx.cs` lines 391-404, and `Guest/SignIn.aspx.cs` lines 138-143.

### 6. Explain CRUD in the Vehicles module.

**Answer:**

- **Create:** `INSERT INTO Vehicles ... VALUES (@reg, @name, ...)` in
  `btnSave_Click`.
- **Read:** `SELECT ... FROM Vehicles ORDER BY Id DESC` in `LoadVehicles`.
- **Update:** `UPDATE Vehicles SET ... WHERE RegistrationNumber = @reg` in
  `btnSave_Click`.
- **Delete:** `DELETE FROM Vehicles WHERE RegistrationNumber = @reg` in
  `gvVehicles_RowCommand`.

**Where to look:** `FleetManager/Vehicles.aspx.cs` lines 40-64, 155-209, and
233-310.

### 7. Why are transactions needed for trips?

**Answer:** Dispatching changes three rows: the trip, the vehicle, and the driver.
Without a transaction, the trip could become `Dispatched` while the vehicle update
fails, leaving contradictory data. The transaction commits all three or rolls back
all three.

**Where to look:** `Dispatcher/Trips.aspx.cs` lines 225-266.

### 8. What does `FOR UPDATE` do?

**Answer:** `FOR UPDATE` locks the selected rows until the transaction ends. It is
used when loading the trip, vehicle, and driver state so two dispatchers cannot both
pass the same availability check and dispatch conflicting trips.

**Where to look:** `Dispatcher/Trips.aspx.cs` lines 130-164.

### 9. How does filtering work?

**Answer:** The filter dropdowns have `AutoPostBack="true"` and
`OnSelectedIndexChanged="Filter_Changed"`. The handler calls `BindAll`, which
applies LINQ `Where` conditions to the loaded list and rebinds the GridView.

**Where to look:** `FleetManager/Vehicles.aspx` lines 42-55 and
`Vehicles.aspx.cs` lines 121-146.

### 10. How does newest-first ordering work?

**Answer:** Queries use `ORDER BY Id DESC` for master records, `ORDER BY CreatedAt
DESC` for trips and notifications, `ORDER BY StartDate DESC` for maintenance, and
`ORDER BY ExpenseDate DESC` for the ledger. `DESC` means the largest ID or latest
date is returned first.

**Where to look:** `Vehicles.aspx.cs` line 43, `Trips.aspx.cs` line 52,
`Maintenance.aspx.cs` line 43, and `FuelExpenses.aspx.cs` line 61.

### 11. How does CSV export work?

**Answer:** The server queries the rows, writes a header and data rows to a
`StringBuilder`, escapes commas and quotes, sets `ContentType = "text/csv"`, adds a
`Content-Disposition` filename, writes the response, and ends the request.

**Where to look:** `SafetyOfficer/Drivers.aspx.cs` lines 307-321 and
`Admin/Reports.aspx.cs` lines 154-197.

### 12. Why is CSV escaping necessary?

**Answer:** A value such as `Patel, Rahul` contains a comma. Without quotes, a
spreadsheet would treat it as two columns. A value containing a quote would break
the file. The `Csv` helper wraps such values in quotes and doubles embedded quotes.

**Where to look:** `Admin/Reports.aspx.cs` lines 189-197.

### 13. How are the charts implemented?

**Answer:** C# queries aggregate values from MySQL and builds JavaScript arrays. It
writes a `<script>` block that creates Chart.js charts. The analytics page has a
14-day trips line chart, a fleet-by-type bar chart, and a fleet-by-status doughnut
chart.

**Where to look:** `Admin/Analytics.aspx.cs` lines 21-191 and
`Admin/Analytics.aspx` line 13.

### 14. Which OOP concepts are used?

**Answer:**

- **Classes and objects:** `Vehicle`, `Driver`, `Trip`, `Expense`,
  `MaintenanceLog`, `NotificationItem`.
- **Encapsulation:** properties and the `Store` property that hides Session access.
- **Inheritance:** feature pages inherit from `ProtectedPage`, which inherits from
  `Page`.
- **Polymorphism:** overridden `OnInit`, `OnLoad`, and `RaisePostBackEvent`.
- **Delegates:** event wirings such as `OnClick` and `OnRowCommand`.
- **Generics:** `List<T>`, `Dictionary<TKey,TValue>`, `HashSet<T>`.
- **LINQ:** `Where`, `FirstOrDefault`, `Sum`, `Count`, `ToList`.

**Where to look:** `03_OOP_and_CSharp_Concepts.md` maps each concept to a file and
line.

### 15. How is authorization implemented?

**Answer:** The role is stored in Session after sign-in. `AuthHelper.RolePages` maps
each role to allowed page keys. `ProtectedPage.OnInit` calls
`AuthHelper.EnsureAuthorized`, which redirects unauthenticated or unauthorized
users. The sidebar hides links as a usability feature, but the server-side check is
the real security boundary.

**Where to look:** `Helpers/AuthHelper.cs` lines 13-52, 125-149, and 155-188.

### 16. How do notifications work?

**Answer:** `NotificationHelper` creates the `Notifications` table if needed,
inserts rows, loads a role-filtered feed, counts unread rows, and marks rows read.
`AdminMaster` displays the feed in the bell panel and refreshes it on `OnPreRender`
so new notifications appear immediately.

**Where to look:** `Helpers/NotificationHelper.cs` lines 57-224 and
`Admin.Master.cs` lines 105-160.

### 17. How is validation implemented?

**Answer:** Validation exists at several levels:

- ASP.NET `RequiredFieldValidator`, `RangeValidator`, and `CompareValidator`.
- Server-side `Page.IsValid` and `TryParse` checks.
- Workflow checks such as "vehicle must be available" and "cargo must not exceed
  capacity".
- Database constraints and affected-row checks.

**Where to look:** `Vehicles.aspx` lines 139-174, `Trips.aspx.cs` lines 166-190,
and `Maintenance.aspx.cs` lines 130-166.

### 18. What happens when a database operation fails?

**Answer:** The code catches `MySqlException`, shows a friendly message where
appropriate, and keeps the form open so the user can correct the input. For
multi-step operations, the transaction is rolled back. `Global.asax.cs` logs
unhandled errors and redirects remote users to the friendly error page.

**Where to look:** `Vehicles.aspx.cs` lines 301-305,
`Maintenance.aspx.cs` lines 210-215, and `Global.asax.cs` lines 15-56.

### 19. Why is the vehicle registration number not editable?

**Answer:** It is the business key used by `Trips`, `FuelLogs`, `Expenses`, and
`MaintenanceLogs`. Changing it would break those relationships. The edit handler
disables `txtReg`, and the update SQL does not include `RegistrationNumber` in the
`SET` list.

**Where to look:** `Vehicles.aspx.cs` line 179 (`txtReg.Enabled = false`) and
lines 253-258 (the update SQL).

### 20. Why is the driver licence number not editable?

**Answer:** The same reason. `LicenseNumber` identifies the driver in the update
statement and in historical trips. The edit handler disables the field at line 163.

**Where to look:** `SafetyOfficer/Drivers.aspx.cs` lines 160-169 and 238-243.

### 21. How is the password stored?

**Answer:** As a PBKDF2-HMAC-SHA256 hash with a random 16-byte salt and 210,000
iterations. The stored format is `iterations|base64(salt)|base64(hash)`. The
verification uses a constant-time comparison.

**Where to look:** `Helpers/PasswordHelper.cs` lines 11-59.

### 22. How does password reset work?

**Answer:** The user requests a reset by email. The server generates 32 random
bytes, stores only the SHA-256 hash of the token with a 30-minute expiry, and emails
the raw token in a link. The reset page validates the token and, in one transaction,
updates the password, marks the token used, and deletes other unused tokens.

**Where to look:** `Helpers/PasswordResetHelper.cs` lines 17-185,
`Guest/ForgotPassword.aspx.cs` lines 29-86, and `Guest/ResetPassword.aspx.cs`
lines 15-74.

### 23. Why does the forgot-password page always show the same message?

**Answer:** To avoid revealing whether an email is registered. The handler silently
does nothing when throttled or when the account does not exist, but still shows the
generic "check your email" panel.

**Where to look:** `Guest/ForgotPassword.aspx.cs` lines 36-85.

### 24. How does the expense ledger combine two tables?

**Answer:** It uses `UNION ALL` to combine `FuelLogs` and `Expenses`. Each row gets
a composite key such as `F12` or `E12` so edit and delete target the correct table.
`UNION ALL` keeps every transaction, even if two rows look similar.

**Where to look:** `FinancialAnalyst/FuelExpenses.aspx.cs` lines 42-84 and
156-200.

### 25. Why does the expense query use `LEFT JOIN`?

**Answer:** An expense may not be assigned to a vehicle. A `LEFT JOIN` keeps the
expense row and lets the query display `Unassigned` instead of dropping it.

**Where to look:** `FuelExpenses.aspx.cs` lines 54-60.

### 26. How is the dashboard different from analytics?

**Answer:** The dashboard shows operational snapshots and the five most recent
trips. Analytics shows aggregate charts: trips per day, fleet by type, and fleet by
status.

**Where to look:** `Admin/Dashboard.aspx.cs` lines 23-134 and
`Admin/Analytics.aspx.cs` lines 21-191.

### 27. What does the Reports page calculate?

**Answer:** Distance from completed trips, freight revenue, fuel litres and cost,
maintenance cost, other expenses, total cost, fuel efficiency, and ROI. If revenue
is missing on legacy rows, it estimates revenue from distance so the ROI card is
still meaningful.

**Where to look:** `Admin/Reports.aspx.cs` lines 66-152.

### 28. How does the application handle concurrency?

**Answer:** Critical workflow reads use `FOR UPDATE` inside a transaction. Updates
also include the expected current status in the `WHERE` clause, and the code checks
that exactly one row changed. If the state changed underneath the request, the
operation stops instead of overwriting it.

**Where to look:** `Trips.aspx.cs` lines 130-164, 237-259, and
`Maintenance.aspx.cs` lines 241-261.

### 29. What would you improve in a larger version?

**Answer:**

- Add a repository or service layer to separate SQL from code-behind.
- Add automated unit and integration tests.
- Add server-side paging for large tables.
- Use database migrations instead of runtime `CREATE TABLE IF NOT EXISTS`.
- Move secrets out of `Web.config` into a secure store.
- Add audit history for status changes.
- Make the notification preference actually suppress the feed.
- Add stronger typed view models and model validation.

### 30. What is the most important design decision?

**Answer:** Keeping authorization on the server. The sidebar is only a convenience.
`ProtectedPage` and `AuthHelper` enforce access for every request, including direct
URLs and forged postbacks.

**Where to look:** `Helpers/AuthHelper.cs` lines 125-188.

## Part B — Live demonstration plan

### Before the demonstration

1. Start MySQL and confirm the `transitops` database is reachable.
2. Build the solution with MSBuild or Visual Studio.
3. Start the site in IIS Express.
4. Have at least one account for each role, or use sign-up to create them.
5. Keep this document and the code open in separate windows.

### Demonstration order (about 10-12 minutes)

| Step | Action | What to say |
|---|---|---|
| 1 | Open `Guest/Home.aspx` | "This is the public marketing layout built on `Site.Master`." |
| 2 | Open `Guest/SignUp.aspx` | "Sign-up validates the role against `AllowedRoles` on the server." |
| 3 | Sign in | "The role comes from the database and is stored in Session." |
| 4 | Show the sidebar | "`ApplySidebarPermissions` hides links the role cannot use." |
| 5 | Try a forbidden URL | "The server redirects and shows the access-denied banner." |
| 6 | Open Vehicles | "Newest first, with status and type filters." |
| 7 | Add a vehicle | "Validators and `Page.IsValid` run before the insert." |
| 8 | Edit the vehicle | "The registration number is locked because it is the business key." |
| 9 | Open Drivers | "Expiry colouring and safety score are calculated in C#." |
| 10 | Export drivers | "The server generates the CSV, not the browser." |
| 11 | Open Trips | "Create a draft, then dispatch it." |
| 12 | Dispatch | "This is a three-row transaction with `FOR UPDATE`." |
| 13 | Complete | "The odometer increases and the vehicle and driver are freed." |
| 14 | Open Maintenance | "Schedule a repair, then close it." |
| 15 | Open Fuel/Expenses | "Fuel and expenses are one ledger via `UNION ALL`." |
| 16 | Open Analytics | "C# supplies the values; Chart.js draws the charts." |
| 17 | Open Reports | "Analyse one vehicle and export the fleet CSV." |
| 18 | Open the bell | "Notifications are persisted and role-filtered." |

### If something goes wrong

**The page shows a database error.**
Check that MySQL is running and that the `TransitOpsDB` connection string in
`Web.config` is correct. The fallback in `DBHelper` points to
`127.0.0.1:3306`, database `transitops`, user `root`, empty password.

**The notification bell does not open.**
Open the browser console. The bell script is inline in `Admin.Master` lines 125-182.
It must be plain JavaScript. TypeScript annotations such as
`var pageMap: Record<string, string>` or `function (e: MouseEvent)` are syntax
errors in a browser `<script>` block and stop the entire block, so no click listener
is attached. The correct form uses `var pageMap = Object.create(null)` and
`function (e)`. Also confirm that `Content/site.css` contains
`.notification-panel.active { display: block; }` at line 214.

**A chart is blank.**
Check that `Scripts/chart.umd.min.js` exists and that the browser console has no
JavaScript errors. The chart script is injected through `litChartData`, so a server
error before that line leaves the chart empty.

**A page redirects to the wrong place.**
Check `AuthHelper.ResolvePageKey` and `RolePages`. If a new page is added, it must
be added to both the resolver and the relevant role sets, otherwise
`EnsureAuthorized` treats it as not allowed.

**A delete does nothing.**
That is often correct. Vehicles and drivers referenced by other tables are protected
by foreign keys. The handler catches `MySqlException` and reloads without removing
the row.

**The CSV opens with all data in one column.**
The file may be using a comma separator while the spreadsheet expects a different
locale separator. The exported file itself is correct CSV; import it with comma as
the delimiter.

## Part C — Questions you may be asked next

### "Why not use MVC?"

Web Forms was chosen for the event-driven, control-based style and the short
learning curve for the team. MVC would be a reasonable alternative, but it would
change the page lifecycle, the control model, and the way validation and postbacks
work. The current design is consistent with the course and the existing codebase.

### "Is the Session role secure?"

The role is set only after a successful database lookup and password verification.
It is stored server-side, not in a cookie the user can edit. The session cookie is
`HttpOnly` and `SameSite=Lax` (`Web.config` line 11). For a production system,
additional hardening such as HTTPS-only cookies and session fixation protection
would be added.

### "Why use Session caching for lists?"

It avoids a database query on every postback during one interaction. After a
change, the page reloads from MySQL so the data is fresh. For a large dataset, the
next step would be paging and short-lived server-side caching instead of storing the
whole list per user.

### "Why is `UNION ALL` used instead of `UNION`?"

`UNION` removes duplicate rows. In a financial ledger, two separate transactions can
legitimately have the same date and amount. `UNION ALL` keeps both, which is the
correct accounting behaviour.

### "What happens if two users dispatch the same vehicle?"

`LoadTripState` uses `FOR UPDATE` to lock the trip, vehicle, and driver rows.
`ValidateAssignment` checks that the vehicle and driver are `Available` and that no
other dispatched trip uses them. The first transaction commits; the second sees the
new state and fails the check, so it rolls back and shows an error.

### "Where is the database schema defined?"

The application creates `Notifications`, `PasswordResetTokens`, and
`ContactMessages` at runtime with `CREATE TABLE IF NOT EXISTS`. The main operational
tables (`Users`, `Vehicles`, `Drivers`, `Trips`, `FuelLogs`, `Expenses`,
`MaintenanceLogs`) are expected to exist in the `transitops` database. The full
relationship explanation is in
[06_Project_DBMS_Table_Relationships.md](06_Project_DBMS_Table_Relationships.md).

### "Which file would you open first to understand the project?"

`README.md` for the overview, then `Helpers/AuthHelper.cs` for access control, then
`Admin.Master` and `Admin.Master.cs` for the shared layout, then one feature page
such as `FleetManager/Vehicles.aspx.cs` for the CRUD pattern.

## Part D — One-paragraph project summary

**Suggested answer:**

> TransitOPS is a role-based fleet-management system built with ASP.NET Web Forms,
> C#, and MySQL. It has five roles: Admin, Fleet Manager, Dispatcher, Safety
> Officer, and Financial Analyst. Each role sees only the pages it is allowed to
> open, and that rule is enforced on the server by `ProtectedPage` and
> `AuthHelper`. The application manages vehicles, drivers, trips, fuel, expenses,
> maintenance, reports, analytics, and notifications. It uses parameterized SQL,
> transactions, and `FOR UPDATE` for safe multi-row workflows, PBKDF2 password
> hashing, single-use password-reset tokens, server-generated CSV exports, and
> Chart.js charts fed by live database values.
