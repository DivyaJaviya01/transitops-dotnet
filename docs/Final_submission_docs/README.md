# TransitOPS Final Submission Documentation

This folder explains the TransitOPS project in plain language. It is written for
someone who has to read the code, run the application, and answer questions about
it in a viva or review.

Every explanation points to the real file and, where useful, the line number or
method name, so you can open the code and see the same thing the document
describes.

## Document index

| # | Document | What it covers |
|---|---|---|
| 1 | [Project Architecture and Database](01_Project_Architecture_and_Database.md) | How the ASP.NET Web Forms app is put together, the request lifecycle, master pages, the database helper, and the main tables. |
| 2 | [CRUD Operations and SQL](02_CRUD_Operations_and_SQL.md) | How each module creates, reads, updates, and deletes data, with the actual SQL and handler names. |
| 3 | [OOP and C# Concepts](03_OOP_and_CSharp_Concepts.md) | Classes, objects, inheritance, overriding, delegates, events, LINQ, generics, and exception handling, using real project code. |
| 4 | [Feature Workflows](04_Feature_Workflows.md) | Sign-up, sign-in, password reset, role-based access, vehicles, drivers, trips, maintenance, expenses, analytics, reports, and notifications. |
| 5 | [Viva Questions and Demo Guide](05_Viva_Questions_and_Demo_Guide.md) | Ready-to-say answers, a live demonstration order, and troubleshooting notes. |
| 6 | [Database Tables and Relationships](06_Project_DBMS_Table_Relationships.md) | The actual schema, primary keys, foreign keys, joins, normalization, indexes, and transactions. |

## The project in one page

| Item | Detail |
|---|---|
| Application type | ASP.NET Web Forms web application |
| Language | C# |
| Framework | .NET Framework 4.7.2 |
| Database | MySQL (database name `transitops`) |
| Data access | `MySql.Data.MySqlClient` with parameterized SQL |
| UI layout | Master pages plus CSS in `Content/site.css` |
| Authentication | Session-based sign-in with PBKDF2 password hashes |
| Authorization | Role-to-page map in `Helpers/AuthHelper.cs` |
| Charts | Chart.js fed by values calculated in C# |
| Exports | Server-generated CSV files |
| Notifications | Persistent rows in the `Notifications` table |

## Roles and their home pages

The role name is stored in `Session["UserRole"]` after sign-in. The mapping below
comes from `AuthHelper.GetHomeUrl` in `TransitOPS_net/Helpers/AuthHelper.cs`
(lines 95-112).

| Role | Home page | Main menu pages |
|---|---|---|
| `Admin` | `Admin/Dashboard.aspx` | Dashboard, Vehicles, Drivers, Trips, Expenses, Maintenance, Reports, Analytics, Settings |
| `FleetManager` | `FleetManager/Vehicles.aspx` | Vehicles, Maintenance, Settings |
| `Dispatcher` | `Dispatcher/Trips.aspx` | Trips, Settings |
| `SafetyOfficer` | `SafetyOfficer/Drivers.aspx` | Drivers, Settings |
| `FinancialAnalyst` | `FinancialAnalyst/FuelExpenses.aspx` | Expenses, Settings |

Self-registration offers all five roles, including `Admin`. The allowed list is
`SignUp.AllowedRoles` in `TransitOPS_net/Guest/SignUp.aspx.cs` (lines 12-15).

## Where the important code lives

| Area | File | Why it matters |
|---|---|---|
| Shared signed-in layout | `TransitOPS_net/Admin.Master` and `Admin.Master.cs` | Sidebar, navbar, notification bell, user name, content placeholder. |
| Public layout | `TransitOPS_net/Site.Master` | Marketing and guest pages. |
| Login and role guard | `TransitOPS_net/Helpers/AuthHelper.cs` | `AuthHelper` and the `ProtectedPage` base class. |
| Database connection | `TransitOPS_net/Data/DBHelper.cs` | One place that opens MySQL connections. |
| Password hashing | `TransitOPS_net/Helpers/PasswordHelper.cs` | PBKDF2-HMAC-SHA256 hash and verify. |
| Password reset | `TransitOPS_net/Helpers/PasswordResetHelper.cs` | Single-use reset tokens. |
| Notifications | `TransitOPS_net/Helpers/NotificationHelper.cs` | Create, read, and mark notifications. |
| Vehicles | `TransitOPS_net/FleetManager/Vehicles.aspx.cs` | Vehicle CRUD and filters. |
| Drivers | `TransitOPS_net/SafetyOfficer/Drivers.aspx.cs` | Driver CRUD, safety score, CSV export. |
| Trips | `TransitOPS_net/Dispatcher/Trips.aspx.cs` | Draft, dispatch, complete, cancel, delete. |
| Maintenance | `TransitOPS_net/FleetManager/Maintenance.aspx.cs` | Schedule, close, and delete maintenance logs. |
| Fuel and expenses | `TransitOPS_net/FinancialAnalyst/FuelExpenses.aspx.cs` | Combined ledger, cost calculator. |
| Reports | `TransitOPS_net/Admin/Reports.aspx.cs` | Per-vehicle analytics and fleet CSV. |
| Analytics | `TransitOPS_net/Admin/Analytics.aspx.cs` | KPI cards and Chart.js charts. |
| Settings | `TransitOPS_net/Admin/Settings.aspx.cs` | Profile and notification preference. |
| Global error handling | `TransitOPS_net/Global.asax.cs` | Logs errors and shows the friendly error page. |
| Configuration | `TransitOPS_net/Web.config` | Framework, session, connection string, SMTP settings. |

## How to read the references

Examples used in these documents:

- `TransitOPS_net/FleetManager/Vehicles.aspx.cs`, `btnSave_Click`, lines 233-310
  means: open that file, find the method `btnSave_Click`, and look at those lines.
- `OnClick="btnSave_Click"` means: the markup attribute that connects the button
  click to the C# method. This connection is called an event wiring or delegate.
- `Session["Vehicles"]` means: a value stored in the current user's server-side
  session.

Line numbers were correct when this documentation was written. If code is added
above a method later, the line numbers move, but the method and control names stay
the same. Use the names as the reliable reference.

## Running the project locally

1. Make sure MySQL is running and the `transitops` database exists.
2. Check the connection string named `TransitOpsDB` in
   `TransitOPS_net/Web.config` (lines 26-28).
3. Open `TransitOPS_net/TransitOPS_net.slnx` in Visual Studio, or build with
   MSBuild.
4. Run the site through IIS Express or Visual Studio's built-in web server.
5. Open `Guest/SignIn.aspx`, sign in, and you are redirected to the home page for
   your role.

The application also has a fallback connection string inside `DBHelper` for local
development, so the site can start even if the `Web.config` entry is missing.

## A note about the notification bell

The bell is opened by a small inline script at the bottom of
`TransitOPS_net/Admin.Master` (lines 125-182). The script must be plain
JavaScript. TypeScript type annotations such as `var pageMap: Record<string, string>`
or `function (e: MouseEvent)` are not valid inside a browser `<script>` block and
stop the whole block from running, which makes the bell appear dead. The working
copy uses plain JavaScript (`var pageMap = Object.create(null)` and
`function (e)`), which is the correct form.
