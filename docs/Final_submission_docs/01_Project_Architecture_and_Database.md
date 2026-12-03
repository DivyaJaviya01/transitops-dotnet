# Project Architecture and Database

This document explains how the TransitOPS application is built and how a single
browser request travels through the code. It also introduces the database tables
and the rules that keep them consistent.

If you only remember one thing, remember this: TransitOPS is a normal ASP.NET Web
Forms application. A page has a markup file (`.aspx`), a C# file (`.aspx.cs`), and
a generated designer file (`.aspx.designer.cs`). The markup describes what the user
sees, the C# file decides what happens, and shared helper classes keep common work
in one place.

## 1. What kind of application is this?

| Question | Answer |
|---|---|
| Is it a website or a web application? | A server-rendered ASP.NET Web Forms web application. |
| Does it use MVC or Web API? | No. It uses Web Forms pages, server controls, postbacks, and code-behind files. |
| Where does the HTML come from? | ASP.NET renders it on the server from `.aspx` markup and C# data binding. |
| Where is the data stored? | MySQL, in the `transitops` database. |
| How does the browser talk to the server? | Normal page requests and postbacks, plus a few small JavaScript behaviours such as the notification menu and Chart.js charts. |
| What keeps the user signed in? | ASP.NET Session, with the role stored in `Session["UserRole"]`. |

## 2. Folder map

The application root is `TransitOPS_net/`. The important folders are:

```text
TransitOPS_net/
├── Admin/                  Admin-only pages: Dashboard, Reports, Analytics, Settings
├── Dispatcher/             Trips page and trip workflow
├── FinancialAnalyst/       Fuel and expense ledger
├── FleetManager/           Vehicles and Maintenance pages
├── SafetyOfficer/          Drivers page
├── Guest/                  Public pages: Home, Features, Pricing, About, Contact,
│                           SignIn, SignUp, ForgotPassword, ResetPassword, Error
├── Helpers/                AuthHelper, NotificationHelper, PasswordHelper,
│                           PasswordResetHelper
├── Data/                   DBHelper (MySQL connection factory)
├── Services/               EmailService (SMTP wrapper for password reset mail)
├── Content/                site.css (shared styling)
├── Scripts/                app.js (small shared client script)
├── App_Data/               mail.config and error log files
├── Admin.Master            Layout for signed-in pages
├── Site.Master             Layout for public/guest pages
├── Global.asax.cs          Application-level error handling
└── Web.config              Framework, session, connection string, SMTP settings
```

Each feature page follows the same three-file pattern. For example, the Vehicles
page consists of:

- `FleetManager/Vehicles.aspx` — layout, GridView, buttons, validators, modals.
- `FleetManager/Vehicles.aspx.cs` — data loading, filtering, CRUD handlers.
- `FleetManager/Vehicles.aspx.designer.cs` — generated fields for controls such as
  `gvVehicles`, `txtReg`, and `btnSave`.

## 3. How one request works

Here is the full journey for a typical page such as the Vehicle Registry.

1. **The browser asks for a page.**
   The user opens `FleetManager/Vehicles.aspx`.

2. **ASP.NET builds the page object.**
   It creates the `Vehicles` class from `Vehicles.aspx.cs` and the master page
   `Admin.Master`.

3. **The master page checks access.**
   `AdminMaster.OnInit` in `Admin.Master.cs` (lines 9-16) calls
   `AuthHelper.EnsureAuthorized(Page)`. If the user is not signed in, or the role
   cannot open this page, the master page becomes invisible and the request is
   redirected.

4. **The base page checks access again.**
   `Vehicles` inherits from `ProtectedPage`. `ProtectedPage.OnInit` in
   `Helpers/AuthHelper.cs` (lines 159-175) performs the same authorization check
   and also sets `ViewStateUserKey` to the session ID. That second check protects
   against a captured form being replayed from another session.

5. **`Page_Load` runs.**
   `Vehicles.Page_Load` (lines 113-119) checks `!IsPostBack`. On the first visit it
   calls `BindAll()` to load and display the data. On a postback it skips the
   initial load because the event handler will do the work.

6. **The user clicks something.**
   For example, the user clicks **+ ADD VEHICLE**, which is wired in
   `Vehicles.aspx` line 12 with `OnClick="btnAddVehicle_Click"`.

7. **The matching event handler runs.**
   ASP.NET calls `btnAddVehicle_Click` in `Vehicles.aspx.cs` (lines 216-226). The
   handler clears the form, enables the registration field, and shows the modal.

8. **The handler talks to MySQL if needed.**
   A save handler builds a parameterized SQL command, opens a connection through
   `DBHelper.GetConnection()`, executes the command, and closes everything with
   `using` blocks.

9. **The page rebinds its data.**
   After a change, the handler calls `Reload()` or `BindAll()` so the GridView
   shows the new state.

10. **ASP.NET renders the response.**
    The browser receives HTML with the updated table, badges, and modal state.

### Why `!IsPostBack` matters

`IsPostBack` is `false` on the first request and `true` when the same page is sent
back because of a button click or dropdown change. Loading data only when
`!IsPostBack` avoids overwriting values the user has just typed or selections the
user has just made.

### Where the lifecycle methods are

| Method | File | Lines | Purpose |
|---|---|---|---|
| `Application_Error` | `Global.asax.cs` | 15-35 | Catches unhandled errors, logs them, redirects remote users to `Guest/Error.aspx`. |
| `AdminMaster.OnInit` | `Admin.Master.cs` | 9-16 | Hides the master page when access is denied. |
| `AdminMaster.Page_Load` | `Admin.Master.cs` | 18-44 | Applies sidebar permissions, fills the user name, binds notifications. |
| `AdminMaster.OnPreRender` | `Admin.Master.cs` | 46-52 | Re-binds notifications after page events so new notifications appear immediately. |
| `ProtectedPage.OnInit` | `Helpers/AuthHelper.cs` | 159-175 | Authorization check and ViewState session binding. |
| `ProtectedPage.OnLoad` | `Helpers/AuthHelper.cs` | 177-181 | Blocks page load when access is denied. |
| `ProtectedPage.RaisePostBackEvent` | `Helpers/AuthHelper.cs` | 183-187 | Blocks postback event handlers when access is denied. |

## 4. The two master pages

A master page is a shared template. It holds the parts that every page repeats:
the navigation, the header, the footer, and a placeholder where the page puts its
own content.

### `Admin.Master` — signed-in layout

`Admin.Master` is used by all role pages through
`MasterPageFile="~/Admin.Master"`. It provides:

| Part | Control / element | Where |
|---|---|---|
| Sidebar | `<aside class="sidebar">` | `Admin.Master` lines 15-56 |
| Main menu links | `navDashboard`, `navVehicles`, `navDrivers`, `navTrips`, `navExpenses`, `navMaintenance`, `navReports`, `navAnalytics` | lines 38-45 |
| Settings and logout | `navSettings`, logout link | lines 52-53 |
| Sidebar collapse button | inline `onclick` toggling `.collapsed` | line 61 |
| Notification bell | `btnNotifications` | lines 67-70 |
| Notification panel | `notificationPanel` | lines 71-102 |
| Notification repeater | `rptNotifications` | lines 80-97 |
| User name and role | `userNameLiteral` | line 107 |
| Access-denied banner | `pnlAccessDenied`, `lblAccessDenied` | lines 115-117 |
| Page content placeholder | `ContentPlaceHolder1` | line 118 |
| Client scripts | `app.js` and the bell script | lines 124-182 |

The code-behind does three important jobs:

1. **Hides links the role cannot use.** `ApplySidebarPermissions` (lines 54-103)
   sets each link's `Visible` property using `AuthHelper.CanAccessPage`. It also
   resolves `~/` URLs with `ResolveUrl`, because a plain HTML `href` does not
   understand the `~/` application-root syntax.

2. **Shows who is signed in.** `Page_Load` reads `Session["UserFullName"]`, then
   `Session["Username"]`, then falls back to the formatted role name (lines 23-30).

3. **Loads notifications.** `BindNotifications` (lines 105-128) asks
   `NotificationHelper.GetFeed(role, 15)` for the latest items, updates the unread
   badge, and binds the repeater.

### `Site.Master` — public layout

`Site.Master` is used by the marketing and guest pages. It contains:

- The TransitOps brand link.
- Links to Features, Pricing, About, Contact, and Dashboard.
- Sign In and Get Started buttons.
- A content placeholder for the page body.
- The public footer.

It does not contain the role sidebar or the notification bell, because those only
make sense after sign-in.

## 5. Security architecture

Security is split into two layers: authentication (who are you?) and authorization
(what are you allowed to open?).

### Authentication

The sign-in flow is in `Guest/SignIn.aspx.cs`:

- `btnSignIn_Click` (lines 74-127) validates the email and password fields.
- `TryAuthenticate` (lines 133-156) runs
  `SELECT FullName, Role, PasswordHash FROM Users WHERE Email = @email LIMIT 1`.
- `PasswordHelper.Verify` compares the entered password with the stored PBKDF2
  hash (see `Helpers/PasswordHelper.cs`, lines 28-43).
- On success, the code stores `UserEmail`, `UserFullName`, `UserRole`, and
  `Username` in Session (lines 119-123), then redirects to the role home page.

The role always comes from the database, never from a hidden field or query
string. That prevents a user from editing the browser and giving themselves a
higher role.

### Authorization

`AuthHelper.RolePages` (`Helpers/AuthHelper.cs`, lines 13-52) is a dictionary that
maps each role to a set of page keys:

```csharp
"Admin"          -> dashboard, vehicles, drivers, trips, expenses,
                    maintenance, reports, analytics, settings
"FleetManager"   -> vehicles, maintenance, settings
"Dispatcher"     -> trips, settings
"SafetyOfficer"  -> drivers, settings
"FinancialAnalyst" -> expenses, settings
```

`AuthHelper.EnsureAuthorized` (lines 125-149) does the real check:

1. Read the role from Session.
2. If there is no role, redirect to `Guest/SignIn.aspx`.
3. Convert the requested path into a page key using `ResolvePageKey`
   (lines 77-93). For example, `/FleetManager/Vehicles.aspx` becomes `vehicles`.
4. If the role cannot access that key, redirect to the role's own home page with
   `?denied=1`.
5. Otherwise, allow the request.

The `?denied=1` flag is what makes the red access-denied banner appear in the
master page (`Admin.Master.cs`, lines 34-40).

### Why hiding a menu item is not enough

The sidebar hides links a role cannot use, but that is only a convenience. A user
could type the URL directly. The server-side check in `ProtectedPage.OnInit` is
what actually stops them. This is an important point to say in a viva: **menu
visibility is usability; server-side authorization is security.**

## 6. Database connection layer

All database access starts with `Data/DBHelper.cs`:

```csharp
public static MySqlConnection GetConnection()
{
    var setting = ConfigurationManager.ConnectionStrings["TransitOpsDB"];
    string connectionString = setting != null && !string.IsNullOrWhiteSpace(setting.ConnectionString)
        ? setting.ConnectionString
        : FallbackConnectionString;

    var connection = new MySqlConnection(connectionString);
    connection.Open();
    return connection;
}
```

The real connection string is in `Web.config` lines 26-28:

```xml
<connectionStrings>
  <add name="TransitOpsDB"
       connectionString="server=127.0.0.1;port=3306;database=transitops;user id=root;password=;"
       providerName="MySql.Data" />
</connectionStrings>
```

If that entry is missing, `DBHelper` uses its built-in fallback. The fallback is
only for local development convenience; production should always use the
configured connection string.

### The standard data-access pattern

Every page follows the same shape:

```csharp
using (var conn = DBHelper.GetConnection())
using (var cmd = new MySqlCommand(query, conn))
using (var rdr = cmd.ExecuteReader())
{
    while (rdr.Read())
    {
        list.Add(new Vehicle
        {
            RegistrationNumber = rdr["RegistrationNumber"].ToString(),
            Name = rdr["Name"].ToString()
        });
    }
}
```

The `using` blocks are important. They dispose the reader, the command, and the
connection even if an exception occurs. This prevents connection leaks.

### Why values are parameterized

Values are added with `cmd.Parameters.AddWithValue("@name", value)` instead of
being pasted into the SQL string. This does two things:

- It stops SQL injection, because the value is sent as data, not as SQL code.
- It handles quotes and special characters correctly.

The only text that is concatenated is trusted SQL structure such as a fixed
`WHERE` clause chosen by the application, never raw user input.

## 7. Main database tables

The full schema and relationship explanation is in
[06_Project_DBMS_Table_Relationships.md](06_Project_DBMS_Table_Relationships.md).
Here is the short version:

| Table | What it stores | Main key | Referenced by |
|---|---|---|---|
| `Users` | Login accounts, full name, email, role, notification preference | `Id` | `PasswordResetTokens.UserId` |
| `Vehicles` | Fleet master records | `Id` | `Trips`, `FuelLogs`, `Expenses`, `MaintenanceLogs` |
| `Drivers` | Driver, licence, contact, safety score | `Id` | `Trips` |
| `Trips` | Delivery/dispatch records | `Id` | — |
| `FuelLogs` | Fuel purchases | `Id` | — |
| `Expenses` | Other operational expenses | `Id` | — |
| `MaintenanceLogs` | Vehicle maintenance records | `Id` | — |
| `Notifications` | Persistent role-aware notifications | `Id` | — |
| `PasswordResetTokens` | Single-use password reset tokens | `Id` | — |
| `ContactMessages` | Public contact-form messages | `Id` | — |

### The central table

`Vehicles` is the master table of the fleet. `Trips`, `FuelLogs`, `Expenses`, and
`MaintenanceLogs` all store a `VehicleId` that points back to `Vehicles.Id`. This
lets one vehicle have many trips, many fuel records, many expenses, and many
maintenance records over time.

`Drivers` is the second master table. `Trips.DriverId` points to `Drivers.Id`.

## 8. Session caching on pages

Several pages keep their loaded list in Session so they do not query MySQL on
every postback. The Vehicles page is a good example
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

The first access loads from MySQL. Later accesses reuse the list. After any
create, update, or delete, the handler calls `Reload()`, which replaces the
Session value with a fresh query result. This keeps the page fast during one
interaction without showing stale data after a change.

The same pattern appears on Drivers (`Session["Drivers"]`), Trips
(`Session["Trips"]`), Expenses (`Session["Expenses"]`), and Maintenance
(`Session["MaintenanceLogs"]`).

## 9. Configuration in `Web.config`

`Web.config` controls the runtime behaviour:

| Setting | Value | Meaning |
|---|---|---|
| `targetFramework` | `4.7.2` | .NET Framework version. |
| `sessionState` | `InProc`, timeout `60` | Session lives in the web server process for 60 minutes. |
| `httpCookies` | `httpOnlyCookies="true"`, `sameSite="Lax"` | Session cookie is not readable by JavaScript and is not sent on most cross-site requests. |
| `customErrors` | `RemoteOnly` | Remote users see the friendly error page; local developers see details. |
| `TransitOpsDB` | MySQL connection string | Database location and credentials. |
| `ValidationSettings:UnobtrusiveValidationMode` | `None` | Keeps the classic ASP.NET validator scripts working. |
| `SmtpHost` and related keys | empty by default | Optional password-reset email settings. |

## 10. Error handling

`Global.asax.cs` contains `Application_Error` (lines 15-35). When an unhandled
exception reaches the application:

1. The exception is read with `Server.GetLastError()`.
2. `ThreadAbortException` is ignored, because it is a normal part of a redirect.
3. `LogError` appends the details to `App_Data/errors.log` (lines 37-56).
4. If the request is local, the detailed error is left visible for debugging.
5. If the request is remote, the error is cleared and the user is redirected to
   `Guest/Error.aspx`.
6. The error page never redirects to itself.

The log write is wrapped in its own `try/catch`, because a logging failure must
never hide the original error.

## 11. Example: opening the Vehicles page step by step

1. Browser requests `/FleetManager/Vehicles.aspx`.
2. ASP.NET creates `TransitOPS_net.FleetManager.Vehicles`, which inherits
   `ProtectedPage`.
3. `ProtectedPage.OnInit` calls `AuthHelper.EnsureAuthorized`.
4. The role is read from `Session["UserRole"]`.
5. `ResolvePageKey` turns the path into `vehicles`.
6. `CanAccessPage("FleetManager", "vehicles")` returns `true`.
7. `AdminMaster.Page_Load` runs, hides links the role cannot use, and binds the
   notification feed.
8. `Vehicles.Page_Load` sees `!IsPostBack` and calls `BindAll()`.
9. `BindAll()` reads the Session-backed list, applies the selected filters, binds
   `gvVehicles`, updates the empty-state label, and recalculates the four stat
   cards.
10. ASP.NET renders the page. The browser shows the table and the sidebar.

## 12. One-minute architecture answer

**Suggested viva answer:**

> TransitOPS is an ASP.NET Web Forms application on .NET Framework 4.7.2, written
> in C# and backed by MySQL. Each feature has an `.aspx` page for markup, an
> `.aspx.cs` code-behind for logic, and a generated designer file for control
> references. Signed-in pages use `Admin.Master` for the sidebar, navbar, user
> information, and notifications; public pages use `Site.Master`. All database
> access goes through `DBHelper.GetConnection()`, and every user value is passed as
> a SQL parameter. Authentication stores the user's role in Session, and
> `ProtectedPage` plus `AuthHelper.EnsureAuthorized` enforce role-based access on
> the server. Multi-step workflows such as trip dispatch use transactions and
> `FOR UPDATE` so the trip, vehicle, and driver cannot end up in contradictory
> states.
