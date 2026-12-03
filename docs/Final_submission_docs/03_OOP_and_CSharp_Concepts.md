# OOP and C# Concepts Used

This document explains the object-oriented and C# features that actually appear in
TransitOPS. Each concept is tied to a real file so you can point at the code during
a viva instead of speaking in general theory.

## 1. Classes and objects

A **class** is a blueprint. An **object** is one usable instance of that blueprint.
TransitOPS uses small model classes to represent one row from a database table.

### The `Vehicle` model

`TransitOPS_net/FleetManager/Vehicles.aspx.cs`, lines 15-24:

```csharp
[Serializable]
public class Vehicle
{
    public string RegistrationNumber { get; set; }
    public string Name { get; set; }
    public string Type { get; set; }
    public string Status { get; set; }
    public double OdometerKm { get; set; }
    public double MaxLoadKg { get; set; }
    public double AcquisitionCost { get; set; }
}
```

### Other model classes

| Model | File | Lines | Represents |
|---|---|---|---|
| `Vehicle` | `FleetManager/Vehicles.aspx.cs` | 15-24 | One row from `Vehicles`. |
| `Driver` | `SafetyOfficer/Drivers.aspx.cs` | 16-25 | One row from `Drivers`. |
| `Trip` | `Dispatcher/Trips.aspx.cs` | 15-27 | One row from `Trips` plus joined vehicle and driver names. |
| `Expense` | `FinancialAnalyst/FuelExpenses.aspx.cs` | 15-27 | One row from `FuelLogs` or `Expenses`, identified by an `F`/`E` key. |
| `MaintenanceLog` | `FleetManager/Maintenance.aspx.cs` | 14-24 | One row from `MaintenanceLogs` plus the vehicle name. |
| `NotificationItem` | `Helpers/NotificationHelper.cs` | 8-42 | One notification row plus display helpers. |
| `TripRow` | `Admin/Dashboard.aspx.cs` | 144-152 | A small display-only row for the dashboard's recent trips. |
| `Vehicle` (report) | `Admin/Reports.aspx.cs` | 14-19 | A small display-only row for the report vehicle list. |

### Objects in practice

When `LoadVehicles()` reads a row, it creates a `Vehicle` object:

```csharp
list.Add(new Vehicle
{
    RegistrationNumber = rdr["RegistrationNumber"].ToString(),
    Name = rdr["Name"].ToString(),
    Type = rdr["Type"].ToString(),
    Status = MapVehicleStatus(rdr["Status"].ToString())
});
```

`new Vehicle { ... }` is object initialisation. It creates the object and sets its
properties in one expression. The result is added to a `List<Vehicle>`, which the
GridView can bind to.

## 2. Properties and encapsulation

A **property** looks like a field but is really a pair of methods (`get` and `set`).
It lets a class control how its data is read or written.

Most model properties are simple auto-properties:

```csharp
public string Status { get; set; }
public double Amount { get; set; }
```

`NotificationItem` uses calculated properties to keep display logic inside the
model (`Helpers/NotificationHelper.cs`, lines 18-41):

```csharp
public string TimeAgo
{
    get { return NotificationHelper.FormatTimeAgo(CreatedAt); }
}

public string ItemCssClass
{
    get { return IsRead ? "notification-item" : "notification-item unread"; }
}

public string TypeCssClass
{
    get
    {
        switch (Type)
        {
            case "Trip": return "notif-type-trip";
            case "Maintenance": return "notif-type-maintenance";
            case "Safety": return "notif-type-safety";
            case "Expense": return "notif-type-expense";
            default: return "notif-type-system";
        }
    }
}
```

The markup can bind directly to `TimeAgo`, `ItemCssClass`, and `TypeCssClass`
without repeating a `switch` or a date calculation in the `.aspx` file.

### Encapsulating Session access with `Store`

The `Store` property hides the fact that the list is cached in Session. From the
outside it looks like a normal list property
(`FleetManager/Vehicles.aspx.cs`, lines 26-38):

```csharp
private List<Vehicle> Store
{
    get
    {
        if (Session["Vehicles"] == null)
        {
            Session["Vehicles"] = LoadVehicles();
        }
        return (List<Vehicle>)Session["Vehicles"];
    }
    set { Session["Vehicles"] = value; }
}
```

The rest of the page writes `Store` and does not need to know whether the data came
from MySQL or from Session. That is encapsulation: the implementation detail is
hidden behind a simple interface.

## 3. Inheritance

Inheritance lets one class reuse another class's behaviour.

### `ProtectedPage` inherits from `Page`

`Helpers/AuthHelper.cs`, line 155:

```csharp
public class ProtectedPage : Page
```

`Page` is the ASP.NET base class for every Web Forms page. `ProtectedPage` adds a
security check on top of it.

### Feature pages inherit from `ProtectedPage`

| Page class | File | Line |
|---|---|---|
| `Vehicles : ProtectedPage` | `FleetManager/Vehicles.aspx.cs` | 12 |
| `Drivers : ProtectedPage` | `SafetyOfficer/Drivers.aspx.cs` | 13 |
| `Trips : ProtectedPage` | `Dispatcher/Trips.aspx.cs` | 12 |
| `Maintenance : ProtectedPage` | `FleetManager/Maintenance.aspx.cs` | 11 |
| `FuelExpenses : ProtectedPage` | `FinancialAnalyst/FuelExpenses.aspx.cs` | 12 |
| `Reports : ProtectedPage` | `Admin/Reports.aspx.cs` | 12 |
| `Analytics : ProtectedPage` | `Admin/Analytics.aspx.cs` | 11 |
| `Settings : ProtectedPage` | `Admin/Settings.aspx.cs` | 8 |
| `Dashboard : ProtectedPage` | `Admin/Dashboard.aspx.cs` | 12 |

Because of inheritance, none of these pages needs to repeat the authentication
code. They all get it from `ProtectedPage`.

### Why this is useful

If the security rule changes, it changes in one place. Every protected page picks
up the new behaviour automatically. This is the main practical benefit of
inheritance in this project.

## 4. Method overriding

**Overriding** means a derived class provides its own version of a method that the
base class already defines as `virtual` or `abstract`.

`ProtectedPage` overrides three ASP.NET lifecycle methods
(`Helpers/AuthHelper.cs`, lines 159-187):

```csharp
protected override void OnInit(EventArgs e)
{
    IsAccessAllowed = AuthHelper.EnsureAuthorized(this);
    base.OnInit(e);

    if (Context != null && Context.Session != null)
    {
        ViewStateUserKey = Context.Session.SessionID;
    }

    if (!IsAccessAllowed)
    {
        Visible = false;
    }
}

protected override void OnLoad(EventArgs e)
{
    if (!IsAccessAllowed) return;
    base.OnLoad(e);
}

protected override void RaisePostBackEvent(
    IPostBackEventHandler sourceControl, string eventArgument)
{
    if (!IsAccessAllowed) return;
    base.RaisePostBackEvent(sourceControl, eventArgument);
}
```

Three things happen here:

1. `OnInit` runs the authorization check before the page does any work.
2. `ViewStateUserKey` is tied to the session ID. This blocks a captured form from
   being replayed in another user's session.
3. `OnLoad` and `RaisePostBackEvent` return early when access is denied, so even a
   forged postback cannot run a button handler.

`AdminMaster` also overrides lifecycle methods
(`Admin.Master.cs`):

- `OnInit` lines 9-16 — authorization.
- `OnPreRender` lines 46-52 — refresh notifications after child page events.

### The `base` keyword

`base.OnInit(e)` calls the original ASP.NET implementation. Overriding does not
throw away the base behaviour; it wraps around it. Forgetting `base.OnInit(e)` can
break ASP.NET's own page setup, which is why it is called explicitly.

## 5. Static classes and utility responsibilities

A **static class** cannot be instantiated. It is used for behaviour that does not
belong to one object.

### `DBHelper`

`Data/DBHelper.cs`, lines 6-22:

```csharp
public static class DBHelper
{
    public static MySqlConnection GetConnection()
    {
        // read connection string, create connection, open it, return it
    }
}
```

Responsibilities:

- Read `TransitOpsDB` from `Web.config`.
- Fall back to a local connection string if the setting is missing.
- Create and open a `MySqlConnection`.
- Return the open connection to the caller.

### `AuthHelper`

`Helpers/AuthHelper.cs`, lines 11-150. Responsibilities:

- Read the current role from Session (`GetCurrentRole`).
- Decide whether the user is signed in (`IsAuthenticated`).
- Check a role against a page key (`CanAccessPage`).
- Turn a URL into a page key (`ResolvePageKey`).
- Return the correct home page for a role (`GetHomeUrl`).
- Redirect unauthenticated or unauthorized requests (`EnsureAuthorized`).

### Other static helpers

| Class | File | Responsibility |
|---|---|---|
| `PasswordHelper` | `Helpers/PasswordHelper.cs` | Hash and verify passwords. |
| `PasswordResetHelper` | `Helpers/PasswordResetHelper.cs` | Create, validate, and redeem reset tokens. |
| `NotificationHelper` | `Helpers/NotificationHelper.cs` | Create, read, and mark notifications. |
| `EmailService` | `Services/EmailService.cs` | Send password-reset email through SMTP. |

Static helpers are appropriate here because these operations are stateless from the
caller's point of view. There is no "one AuthHelper object per user"; the helper
reads the current user's Session when it is called.

## 6. Partial classes

ASP.NET Web Forms splits one page class across multiple files with the `partial`
keyword.

For the Vehicles page:

- `FleetManager/Vehicles.aspx.cs` contains the logic and event handlers.
- `FleetManager/Vehicles.aspx.designer.cs` contains generated declarations for
  controls such as `gvVehicles`, `txtReg`, `ddlStatus`, and `btnSave`.

At compile time the two files become one class. That is why the code-behind can
write `gvVehicles.DataSource = ...` without declaring `gvVehicles` itself.

The generated file is normally not edited by hand, because Visual Studio rewrites
it when the markup changes.

## 7. Delegates and event handlers

A **delegate** is a type-safe reference to a method. ASP.NET uses delegates to
connect a UI event to a C# method. In markup, this connection is written as an
`On...` attribute.

### How the wiring looks

Example from `FleetManager/Vehicles.aspx` line 178:

```aspx
<asp:Button ID="btnSave" runat="server"
            Text="Save Vehicle"
            ValidationGroup="AddVehicle"
            OnClick="btnSave_Click" />
```

`OnClick` is the event. `btnSave_Click` is the method that ASP.NET calls. The
method signature must match the delegate the event expects.

### Real event wirings in the project

| Markup file | Line | Event attribute | C# handler | Delegate shape |
|---|---|---|---|---|
| `FleetManager/Vehicles.aspx` | 12 | `OnClick="btnAddVehicle_Click"` | `btnAddVehicle_Click` | `EventHandler` |
| `FleetManager/Vehicles.aspx` | 42 | `OnSelectedIndexChanged="Filter_Changed"` | `Filter_Changed` | `EventHandler` |
| `FleetManager/Vehicles.aspx` | 62 | `OnRowCommand="gvVehicles_RowCommand"` | `gvVehicles_RowCommand` | `GridViewCommandEventHandler` |
| `SafetyOfficer/Drivers.aspx` | 56 | `OnRowCommand="gvDrivers_RowCommand"` | `gvDrivers_RowCommand` | `GridViewCommandEventHandler` |
| `Dispatcher/Trips.aspx` | 19 | `OnRowCommand="gvTrips_RowCommand"` | `gvTrips_RowCommand` | `GridViewCommandEventHandler` |
| `FleetManager/Maintenance.aspx` | 32 | `OnRowCommand="gvLogs_RowCommand"` | `gvLogs_RowCommand` | `GridViewCommandEventHandler` |
| `FinancialAnalyst/FuelExpenses.aspx` | 33 | `OnRowCommand="gvExpenses_RowCommand"` | `gvExpenses_RowCommand` | `GridViewCommandEventHandler` |
| `Admin/Reports.aspx` | 38 | `OnRowCommand="gvVehicles_RowCommand"` | `gvVehicles_RowCommand` | `GridViewCommandEventHandler` |
| `Admin/Settings.aspx` | 99 | `OnCheckedChanged="chkNotifications_CheckedChanged"` | `chkNotifications_CheckedChanged` | `EventHandler` |
| `Admin.Master` | 77 | `OnClick="btnMarkAllRead_Click"` | `btnMarkAllRead_Click` | `EventHandler` |
| `Admin.Master` | 80 | `OnItemCommand="rptNotifications_ItemCommand"` | `rptNotifications_ItemCommand` | `RepeaterCommandEventHandler` |
| `Guest/SignIn.aspx` | 100 | `OnClick="btnSignIn_Click"` | `btnSignIn_Click` | `EventHandler` |
| `Guest/SignUp.aspx` | 110 | `OnClick="btnSignUp_Click"` | `btnSignUp_Click` | `EventHandler` |
| `Guest/Contact.aspx` | 174 | `OnClick="btnSubmit_Click"` | `btnSubmit_Click` | `EventHandler` |

### The standard handler signature

A simple click handler receives the sender and an `EventArgs`:

```csharp
protected void Filter_Changed(object sender, EventArgs e)
{
    BindAll();
}
```

A GridView command handler receives a more specific argument that contains the
command name and command argument:

```csharp
protected void gvVehicles_RowCommand(object sender, GridViewCommandEventArgs e)
{
    string reg = e.CommandArgument.ToString();

    if (e.CommandName == "View") { ... }
    else if (e.CommandName == "EditVehicle") { ... }
    else if (e.CommandName == "DeleteVehicle") { ... }
}
```

The `CommandName` and `CommandArgument` come from the LinkButton inside the row
template:

```aspx
<asp:LinkButton ID="lnkEdit" runat="server"
                CommandName="EditVehicle"
                CommandArgument='<%# Eval("RegistrationNumber") %>' />
```

This is the pattern that lets one GridView handler serve View, Edit, and Delete.

### The Repeater command handler

The notification list uses a `Repeater` instead of a `GridView`. Its handler
receives `RepeaterCommandEventArgs`
(`Admin.Master.cs`, lines 136-160):

```csharp
protected void rptNotifications_ItemCommand(object source, RepeaterCommandEventArgs e)
{
    if (e.CommandName != "OpenNotification") return;

    string raw = Convert.ToString(e.CommandArgument) ?? string.Empty;
    string[] parts = raw.Split(new[] { '|' }, 2);

    int notifId;
    if (parts.Length > 0 && int.TryParse(parts[0], out notifId))
    {
        NotificationHelper.MarkAsRead(notifId);
    }

    string targetUrl = parts.Length > 1 ? parts[1] : string.Empty;
    // check role access, then redirect
}
```

The `CommandArgument` is built in the markup as
`<%# Eval("Id") + "|" + Eval("LinkUrl") %>` (`Admin.Master` line 85). The handler
splits it back into the notification ID and the target URL.

### JavaScript event handlers

The browser side also uses delegates in the form of callback functions. The
notification bell script (`Admin.Master` lines 160-179) registers three listeners:

```javascript
bell.addEventListener('click', function (e) {
    e.preventDefault();
    e.stopPropagation();
    var isOpen = notificationPanel.classList.toggle('active');
    notificationBell.setAttribute('aria-expanded', isOpen ? 'true' : 'false');
});

document.addEventListener('click', function (e) {
    if (e.target instanceof Node &&
        notificationPanel.classList.contains('active') &&
        !notificationWrapper.contains(e.target)) {
        notificationPanel.classList.remove('active');
        notificationBell.setAttribute('aria-expanded', 'false');
    }
});

document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && notificationPanel.classList.contains('active')) {
        notificationPanel.classList.remove('active');
        notificationBell.setAttribute('aria-expanded', 'false');
    }
});
```

These are plain JavaScript functions passed to `addEventListener`. The same idea as
a C# delegate: a method reference that the event source calls later.

## 8. Lambda expressions and LINQ

A **lambda expression** is a short inline function. In C# it uses the `=>` syntax:

```csharp
v => v.Status == status
```

This means "given `v`, return whether `v.Status` equals `status`".

LINQ methods use lambdas to filter, search, and aggregate collections.

### Filtering

`FleetManager/Vehicles.aspx.cs`, lines 126-129:

```csharp
if (!string.IsNullOrEmpty(status))
    list = list.Where(v => v.Status == status).ToList();

if (!string.IsNullOrEmpty(type))
    list = list.Where(v => v.Type == type).ToList();
```

### Finding one object

`Vehicles.aspx.cs`, line 160:

```csharp
var v = Store.FirstOrDefault(x => x.RegistrationNumber == reg);
```

`FirstOrDefault` returns the first match, or `null` if there is no match. The code
checks for `null` before using the result.

### Counting and summing

`Drivers.aspx.cs`, lines 125-129:

```csharp
int onTrip = all.Count(d => d.Status == "On Trip");
lblOnTripPct.Text = all.Count > 0
    ? Math.Round(onTrip * 100.0 / all.Count) + "%"
    : "0%";
lblAvailable.Text = all.Count(d => d.Status == "Available").ToString();
lblAvgSafety.Text = all.Count > 0
    ? (all.Sum(d => d.SafetyScore) / (double)all.Count).ToString("F1")
    : "0";
```

`FuelExpenses.aspx.cs`, lines 147-149:

```csharp
var rows = Store.Where(x => x.VehicleReg == reg).ToList();
double fuel = rows.Where(x => x.IsFuel).Sum(x => x.Amount);
double other = rows.Where(x => !x.IsFuel).Sum(x => x.Amount);
```

### Why LINQ is used instead of more SQL

The page has already loaded the list. Filtering that list in memory avoids a
database round trip for every dropdown change. For a small fleet-management
dataset this is fast and keeps the filter logic easy to read. A larger dataset
would move these filters into SQL and add paging.

## 9. Generics

**Generics** let a class or method work with a type chosen by the caller, while
still being type-safe.

Examples in TransitOPS:

```csharp
List<Vehicle>
List<Driver>
List<Trip>
List<Expense>
List<MaintenanceLog>
Dictionary<string, HashSet<string>>
```

### `List<T>`

`List<Vehicle>` can only contain `Vehicle` objects. The compiler rejects an attempt
to add a `Driver`. When reading an item, no cast is needed:

```csharp
Vehicle v = Store.FirstOrDefault(...);   // already a Vehicle
```

### `Dictionary<string, HashSet<string>>`

`AuthHelper.RolePages` (`Helpers/AuthHelper.cs`, lines 13-52) is a dictionary whose
key is a role name and whose value is a set of page keys:

```csharp
private static readonly Dictionary<string, HashSet<string>> RolePages =
    new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
    {
        {
            "Admin",
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "dashboard", "vehicles", "drivers", "trips", "expenses",
                "maintenance", "reports", "analytics", "settings"
            }
        },
        // ...
    };
```

Why this shape?

- The dictionary gives a fast lookup by role.
- The `HashSet` gives a fast membership test for a page key.
- `StringComparer.OrdinalIgnoreCase` makes `"Admin"` and `"admin"` behave the same,
  which avoids case bugs.

### Generic method arguments in the framework

`GridView.DataSource` accepts `object`, but in practice it receives a
`List<Vehicle>` or `List<Driver>`. The GridView then reflects over the item type to
evaluate `Eval("RegistrationNumber")` in the markup.

## 10. Exception handling

Database work can fail for reasons the application cannot control: the database is
down, a duplicate key is inserted, or a foreign key blocks a delete.

TransitOPS uses `try/catch` around those operations.

### Duplicate or blocked insert

`Vehicles.aspx.cs`, lines 301-305:

```csharp
catch (MySqlException)
{
    // Duplicate registration or invalid value: keep modal open
    // so the user can correct it.
    return;
}
```

Returning without clearing the form keeps the user's input visible.

### Blocked delete

`Vehicles.aspx.cs`, lines 203-206:

```csharp
catch (MySqlException)
{
    // Row is referenced by trips/maintenance; leave it in place.
}
Reload();
```

The page reloads, so the user sees that the row is still there. The database
relationship is the final guard against orphaned data.

### Transaction rollback

`Maintenance.aspx.cs`, lines 185-205:

```csharp
if (cmd.ExecuteNonQuery() != 1)
{
    transaction.Rollback();
    lblModalError.Text = "The vehicle could not be placed in maintenance.";
    lblModalError.Visible = true;
    return;
}
```

If the maintenance insert succeeds but the vehicle status update fails, the whole
transaction is rolled back. The database is never left with a log that says
"Active" while the vehicle is still "Available".

### Global fallback

Even with local handling, an unexpected exception can escape. `Global.asax.cs`
`Application_Error` (lines 15-35) logs it and redirects remote users to
`Guest/Error.aspx`. Local requests keep the detailed error for debugging.

## 11. Abstraction through helper classes

**Abstraction** means hiding complicated details behind a simple operation.

The pages do not know how notifications are stored. They call:

```csharp
NotificationHelper.Add(
    "Trip Completed",
    "The trip was completed successfully.",
    "Trip",
    "Dispatcher",
    "~/Dispatcher/Trips.aspx");
```

Inside `NotificationHelper.Add` (`Helpers/NotificationHelper.cs`, lines 155-183),
the helper:

1. Validates the title and message.
2. Ensures the `Notifications` table exists.
3. Normalises the notification type.
4. Builds a parameterized `INSERT`.
5. Swallows database errors so a notification failure never breaks the main
   workflow.

The page only sees one method call. That is abstraction in practice.

The same idea applies to `DBHelper.GetConnection()`, `PasswordHelper.Hash`, and
`PasswordResetHelper.CreateToken`.

## 12. Polymorphism summary

**Polymorphism** means "many forms": the same call can behave differently depending
on the actual type.

In TransitOPS the important examples are:

1. **Lifecycle overriding.** ASP.NET calls `OnInit` on a page. For a protected page,
   the `ProtectedPage` version runs the authorization check before the framework's
   normal work. The framework does not need to know which concrete page it is.

2. **A common base type.** A `Vehicles` page, a `Trips` page, and a `Drivers` page
   can all be treated as a `Page` (or as a `ProtectedPage`) while each has its own
   `Page_Load` behaviour.

3. **Event delegates.** The same `EventHandler` delegate type can point to
   `btnSave_Click`, `Filter_Changed`, or `btnSignIn_Click`. The event source calls
   whatever method is wired to it.

4. **Model binding.** A GridView can bind a `List<Vehicle>` or a `List<Driver>`
   because both are collections of objects with public properties. The markup uses
   property names, and the grid evaluates them at runtime.

## 13. Concepts that are not heavily used

The project does not define custom interfaces or abstract domain classes. It does
not use a repository pattern, dependency injection, or a separate service layer for
most features.

That is a deliberate trade-off for a teaching/submission project:

- Fewer layers are easier to follow.
- Web Forms code-behind is direct and visual.
- The helper classes already remove the most repetitive work.

In a larger production version, the natural next steps would be:

- `IRepository<T>` or a service layer to separate SQL from pages.
- Dependency injection for testability.
- Interfaces for `INotificationService` and `IEmailService`.
- Unit tests for workflow rules such as dispatch validation.

## 14. One-minute OOP answer

**Suggested viva answer:**

> TransitOPS uses classes as row models, for example `Vehicle`, `Driver`, `Trip`,
> and `Expense`. Properties expose the data, and calculated properties such as
> `NotificationItem.TimeAgo` keep display logic in the model. Inheritance is used
> through `ProtectedPage`, which extends ASP.NET `Page` and adds authentication and
> authorization; every role page inherits from it. `ProtectedPage` overrides
> `OnInit`, `OnLoad`, and `RaisePostBackEvent` to block unauthorized work, which is
> also an example of polymorphism. Static helpers such as `DBHelper`,
> `AuthHelper`, and `NotificationHelper` provide shared services. Delegates connect
> markup events such as `OnClick` and `OnRowCommand` to C# handlers. LINQ and
> lambdas handle filtering and aggregation, and generics such as `List<T>` and
> `Dictionary<string, HashSet<string>>` provide type safety.
