using System;
using System.Collections.Generic;
using System.Web;
using System.Web.UI;

namespace TransitOPS_net.Helpers
{
    /// <summary>
    /// Central Role-Based Access Control (RBAC) helper and base Page guard.
    /// </summary>
    public static class AuthHelper
    {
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
                {
                    "FleetManager",
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "vehicles", "maintenance", "settings"
                    }
                },
                {
                    "Dispatcher",
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "trips", "settings"
                    }
                },
                {
                    "SafetyOfficer",
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "drivers", "settings"
                    }
                },
                {
                    "FinancialAnalyst",
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "expenses", "reports", "analytics", "settings"
                    }
                }
            };

        public static string GetCurrentRole(HttpContext context)
        {
            if (context == null || context.Session == null) return null;
            return context.Session["UserRole"] as string;
        }

        public static bool IsAuthenticated(HttpContext context)
        {
            return !string.IsNullOrWhiteSpace(GetCurrentRole(context));
        }

        public static bool CanAccessPage(string role, string pageKey)
        {
            if (string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(pageKey))
                return false;

            HashSet<string> allowed;
            if (!RolePages.TryGetValue(role.Trim(), out allowed))
                return false;

            return allowed.Contains(pageKey.Trim());
        }

        public static string ResolvePageKey(string virtualPath)
        {
            if (string.IsNullOrWhiteSpace(virtualPath)) return string.Empty;
            string path = virtualPath.ToLowerInvariant();

            if (path.EndsWith("/admin/dashboard.aspx")) return "dashboard";
            if (path.EndsWith("/fleetmanager/vehicles.aspx")) return "vehicles";
            if (path.EndsWith("/safetyofficer/drivers.aspx")) return "drivers";
            if (path.EndsWith("/dispatcher/trips.aspx")) return "trips";
            if (path.EndsWith("/financialanalyst/fuelexpenses.aspx")) return "expenses";
            if (path.EndsWith("/fleetmanager/maintenance.aspx")) return "maintenance";
            if (path.EndsWith("/admin/reports.aspx")) return "reports";
            if (path.EndsWith("/admin/analytics.aspx")) return "analytics";
            if (path.EndsWith("/admin/settings.aspx")) return "settings";

            return string.Empty;
        }

        public static string GetHomeUrl(string role)
        {
            switch (role)
            {
                case "FleetManager":
                    return "~/FleetManager/Vehicles.aspx";
                case "Dispatcher":
                    return "~/Dispatcher/Trips.aspx";
                case "SafetyOfficer":
                    return "~/SafetyOfficer/Drivers.aspx";
                case "FinancialAnalyst":
                    return "~/FinancialAnalyst/FuelExpenses.aspx";
                case "Admin":
                    return "~/Admin/Dashboard.aspx";
                default:
                    return "~/Guest/SignIn.aspx";
            }
        }

        public static string FormatRoleName(string role)
        {
            switch (role)
            {
                case "FleetManager": return "Fleet Manager";
                case "SafetyOfficer": return "Safety Officer";
                case "FinancialAnalyst": return "Financial Analyst";
                default: return string.IsNullOrEmpty(role) ? "Guest" : role;
            }
        }

        public static bool EnsureAuthorized(Page page)
        {
            if (page == null) return false;
            HttpContext ctx = HttpContext.Current;
            if (ctx == null) return false;

            string role = GetCurrentRole(ctx);
            if (string.IsNullOrWhiteSpace(role))
            {
                ctx.Response.Redirect(page.ResolveUrl("~/Guest/SignIn.aspx"), false);
                ctx.ApplicationInstance.CompleteRequest();
                return false;
            }

            string pageKey = ResolvePageKey(ctx.Request.AppRelativeCurrentExecutionFilePath);
            if (!CanAccessPage(role, pageKey))
            {
                string target = page.ResolveUrl(GetHomeUrl(role)) + "?denied=1";
                ctx.Response.Redirect(target, false);
                ctx.ApplicationInstance.CompleteRequest();
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Base Page for all authenticated role-scoped screens. Blocks unauthorized Page_Load and postbacks.
    /// </summary>
    public class ProtectedPage : Page
    {
        protected bool IsAccessAllowed { get; private set; }

        protected override void OnInit(EventArgs e)
        {
            IsAccessAllowed = AuthHelper.EnsureAuthorized(this);
            base.OnInit(e);

            // Bind the view state MAC to this session, which blocks cross-site
            // POST replay of a form captured from another user's session.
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

        protected override void RaisePostBackEvent(IPostBackEventHandler sourceControl, string eventArgument)
        {
            if (!IsAccessAllowed) return;
            base.RaisePostBackEvent(sourceControl, eventArgument);
        }
    }
}

