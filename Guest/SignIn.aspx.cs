using System;
using System.Web;
using System.Web.Caching;
using System.Web.UI;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Guest
{
    public partial class SignIn : System.Web.UI.Page
    {
        private const int MaxFailedAttempts = 5;
        private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(5);

        private static string AttemptKey(string email)
        {
            string ip = HttpContext.Current != null ? HttpContext.Current.Request.UserHostAddress : string.Empty;
            return "transitops|login|" + (email ?? string.Empty) + "|" + ip;
        }

        private static bool IsLockedOut(string email)
        {
            object value = HttpRuntime.Cache[AttemptKey(email)];
            return value is DateTime lockedUntil && lockedUntil > DateTime.UtcNow;
        }

        private static void RegisterFailure(string email)
        {
            string counterKey = AttemptKey(email) + "|count";
            int count = (HttpRuntime.Cache[counterKey] as int?) ?? 0;
            count++;

            if (count >= MaxFailedAttempts)
            {
                DateTime expiry = DateTime.UtcNow.Add(LockoutWindow);
                HttpRuntime.Cache.Insert(AttemptKey(email), expiry, null, expiry, Cache.NoSlidingExpiration);
                HttpRuntime.Cache.Remove(counterKey);
            }
            else
            {
                DateTime expiry = DateTime.UtcNow.Add(LockoutWindow);
                HttpRuntime.Cache.Insert(counterKey, count, null, expiry, Cache.NoSlidingExpiration);
            }
        }

        private static void ClearFailures(string email)
        {
            HttpRuntime.Cache.Remove(AttemptKey(email));
            HttpRuntime.Cache.Remove(AttemptKey(email) + "|count");
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (IsPostBack) return;

            // SignIn.aspx?logout=1 clears the session (used by the dashboard Logout link).
            if (string.Equals(Request.QueryString["logout"], "1", StringComparison.OrdinalIgnoreCase))
            {
                Session.Clear();
                Session.Abandon();
                return;
            }

            // Already authenticated users go straight to their role home page.
            object role = Session["UserRole"];
            if (role != null)
            {
                Response.Redirect(AuthHelper.GetHomeUrl(role.ToString()), false);
                Context.ApplicationInstance.CompleteRequest();
            }
        }

        protected void btnSignIn_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            lblError.Visible = false;

            string email = (txtEmail.Text ?? string.Empty).Trim().ToLowerInvariant();
            string password = txtPassword.Text ?? string.Empty;

            if (email.Length == 0)
            {
                ShowError("Email is required.");
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                ShowError("Password is required.");
                return;
            }

            if (IsLockedOut(email))
            {
                ShowError("Too many failed attempts. Please try again in a few minutes.");
                return;
            }

            string fullName;
            string role;

            try
            {
                if (!TryAuthenticate(email, password, out fullName, out role))
                {
                    RegisterFailure(email);
                    ShowError("Invalid email or password.");
                    return;
                }
            }
            catch (MySqlException)
            {
                ShowError("Could not reach the database. Please try again.");
                return;
            }

            ClearFailures(email);
            Session.Clear();
            Session["UserEmail"] = email;
            Session["UserFullName"] = fullName;
            Session["UserRole"] = role;
            Session["Username"] = fullName;

            Response.Redirect(AuthHelper.GetHomeUrl(role), false);
            Context.ApplicationInstance.CompleteRequest();
        }

        /// <summary>
        /// Looks up the account by email and verifies the PBKDF2 hash stored in Users.PasswordHash.
        /// The role always comes from the database - never from the browser.
        /// </summary>
        private static bool TryAuthenticate(string email, string password, out string fullName, out string role)
        {
            fullName = null;
            role = null;

            const string sql = "SELECT FullName, Role, PasswordHash FROM Users WHERE Email = @email LIMIT 1";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@email", email);

                using (var rdr = cmd.ExecuteReader())
                {
                    if (!rdr.Read()) return false;

                    fullName = rdr.GetString("FullName");
                    role = rdr.GetString("Role");
                    string storedHash = rdr.GetString("PasswordHash");

                    return PasswordHelper.Verify(password, storedHash);
                }
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
