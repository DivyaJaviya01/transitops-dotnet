using System;
using System.Web.UI.WebControls;
using TransitOPS_net.Helpers;

namespace TransitOPS_net
{
    public partial class AdminMaster : System.Web.UI.MasterPage
    {
        protected override void OnInit(EventArgs e)
        {
            base.OnInit(e);
            if (!AuthHelper.EnsureAuthorized(Page))
            {
                Visible = false;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            string role = AuthHelper.GetCurrentRole(Context);
            ApplySidebarPermissions(role);

            string username = Session["UserFullName"] as string;
            if (string.IsNullOrEmpty(username))
                username = Session["Username"] as string;
            if (string.IsNullOrEmpty(username))
                username = AuthHelper.FormatRoleName(role);

            if (userNameLiteral != null)
                userNameLiteral.Text = string.Format("{0} ({1})", username, AuthHelper.FormatRoleName(role));

            if (!IsPostBack)
            {
                if (string.Equals(Request.QueryString["denied"], "1", StringComparison.Ordinal))
                {
                    pnlAccessDenied.Visible = true;
                    lblAccessDenied.Text = string.Format(
                        "Access denied: your current role ({0}) does not have permission to open that page.",
                        AuthHelper.FormatRoleName(role));
                }

                BindNotifications();
            }
        }

        protected override void OnPreRender(EventArgs e)
        {
            base.OnPreRender(e);
            if (!Visible) return;
            // Re-bind after child page events so newly created notifications appear immediately.
            BindNotifications();
        }

        private void ApplySidebarPermissions(string role)
        {
            // Server controls do not expand "~/" in a plain href attribute, so
            // resolve every menu URL explicitly before rendering.
            if (navDashboard != null)
            {
                navDashboard.HRef = ResolveUrl("~/Admin/Dashboard.aspx");
                navDashboard.Visible = AuthHelper.CanAccessPage(role, "dashboard");
            }
            if (navVehicles != null)
            {
                navVehicles.HRef = ResolveUrl("~/FleetManager/Vehicles.aspx");
                navVehicles.Visible = AuthHelper.CanAccessPage(role, "vehicles");
            }
            if (navDrivers != null)
            {
                navDrivers.HRef = ResolveUrl("~/SafetyOfficer/Drivers.aspx");
                navDrivers.Visible = AuthHelper.CanAccessPage(role, "drivers");
            }
            if (navTrips != null)
            {
                navTrips.HRef = ResolveUrl("~/Dispatcher/Trips.aspx");
                navTrips.Visible = AuthHelper.CanAccessPage(role, "trips");
            }
            if (navExpenses != null)
            {
                navExpenses.HRef = ResolveUrl("~/FinancialAnalyst/FuelExpenses.aspx");
                navExpenses.Visible = AuthHelper.CanAccessPage(role, "expenses");
            }
            if (navMaintenance != null)
            {
                navMaintenance.HRef = ResolveUrl("~/FleetManager/Maintenance.aspx");
                navMaintenance.Visible = AuthHelper.CanAccessPage(role, "maintenance");
            }
            if (navReports != null)
            {
                navReports.HRef = ResolveUrl("~/Admin/Reports.aspx");
                navReports.Visible = AuthHelper.CanAccessPage(role, "reports");
            }
            if (navAnalytics != null)
            {
                navAnalytics.HRef = ResolveUrl("~/Admin/Analytics.aspx");
                navAnalytics.Visible = AuthHelper.CanAccessPage(role, "analytics");
            }
            if (navSettings != null)
            {
                navSettings.HRef = ResolveUrl("~/Admin/Settings.aspx");
                navSettings.Visible = AuthHelper.CanAccessPage(role, "settings");
            }
        }

        private void BindNotifications()
        {
            string role = AuthHelper.GetCurrentRole(Context);
            var feed = NotificationHelper.GetFeed(role, 15);

            if (feed.UnreadCount > 0)
            {
                lblNotifBadge.Text = feed.UnreadCount > 99 ? "99+" : feed.UnreadCount.ToString();
                lblNotifBadge.Visible = true;
                lblPanelCount.Text = feed.UnreadCount + " new";
                lblPanelCount.Visible = true;
                btnMarkAllRead.Visible = true;
            }
            else
            {
                lblNotifBadge.Visible = false;
                lblPanelCount.Visible = false;
                btnMarkAllRead.Visible = false;
            }

            rptNotifications.DataSource = feed.Items;
            rptNotifications.DataBind();
            pnlNoNotifications.Visible = feed.Items.Count == 0;
        }

        protected void btnMarkAllRead_Click(object sender, EventArgs e)
        {
            string role = AuthHelper.GetCurrentRole(Context);
            NotificationHelper.MarkAllAsRead(role);
        }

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
            if (!string.IsNullOrWhiteSpace(targetUrl))
            {
                string role = AuthHelper.GetCurrentRole(Context);
                string pageKey = AuthHelper.ResolvePageKey(targetUrl);
                if (string.IsNullOrEmpty(pageKey) || AuthHelper.CanAccessPage(role, pageKey))
                {
                    Response.Redirect(ResolveUrl(targetUrl), false);
                    Context.ApplicationInstance.CompleteRequest();
                }
            }
        }
    }
}
