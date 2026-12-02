using System;
using System.IO;
using System.Web;
using System.Web.Caching;
using System.Web.Hosting;
using System.Web.UI;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;
using TransitOPS_net.Services;

namespace TransitOPS_net.Guest
{
    public partial class ForgotPassword : Page
    {
        private const int MaxRequests = 3;
        private static readonly TimeSpan ThrottleWindow = TimeSpan.FromMinutes(15);

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                pnlRequest.Visible = true;
                pnlSent.Visible = false;
                lblError.Visible = false;
            }
        }

        protected void btnSend_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            lblError.Visible = false;

            string email = (txtEmail.Text ?? string.Empty).Trim().ToLowerInvariant();

            // Silently no-op when throttled: the user still sees the generic
            // "check your email" message, so this cannot be used to probe accounts.
            if (!IsThrottled(email))
            {
                RegisterAttempt(email);

                try
                {
                    int? userId = FindUserId(email);
                    if (userId.HasValue)
                    {
                        string token = PasswordResetHelper.CreateToken(userId.Value);
                        string resetUrl = PasswordResetHelper.BuildResetUrl(token, Request);

                        string sendError;
                        bool sent = EmailService.TrySend(
                            email,
                            "Reset your TransitOps password",
                            BuildEmailBody(resetUrl),
                            out sendError);

                        // Email is optional in this project. Locally we surface the
                        // link so the flow can be tested end to end.
                        if (!sent)
                        {
                            LogSendFailure(sendError);

                            if (Request.IsLocal)
                            {
                                lnkReset.NavigateUrl = resetUrl;
                                lnkReset.Text = "Open password reset link \u2192";
                                pnlDevLink.Visible = true;
                            }
                        }
                    }
                }
                catch (MySqlException)
                {
                    ShowError("We could not process that request right now. Please try again.");
                    return;
                }
                catch (Exception)
                {
                    ShowError("We could not process that request right now. Please try again.");
                    return;
                }
            }

            pnlRequest.Visible = false;
            pnlSent.Visible = true;
        }

        private static int? FindUserId(string email)
        {
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(
                "SELECT Id FROM Users WHERE Email = @email LIMIT 1", conn))
            {
                cmd.Parameters.AddWithValue("@email", email);
                object result = cmd.ExecuteScalar();
                return result == null || result == DBNull.Value
                    ? (int?)null
                    : Convert.ToInt32(result);
            }
        }

        private static string BuildEmailBody(string resetUrl)
        {
            return
                "Hello,\r\n\r\n" +
                "We received a request to reset the password for your TransitOps account.\r\n\r\n" +
                "Choose a new password here:\r\n" +
                resetUrl + "\r\n\r\n" +
                "This link expires in 30 minutes and can only be used once.\r\n" +
                "If you did not request a reset, you can safely ignore this email.\r\n\r\n" +
                "TransitOps";
        }

        private static string ThrottleKey(string email)
        {
            string ip = HttpContext.Current != null ? HttpContext.Current.Request.UserHostAddress : string.Empty;
            return "transitops|pwreset|" + email + "|" + ip;
        }

        private static bool IsThrottled(string email)
        {
            object value = HttpRuntime.Cache[ThrottleKey(email)];
            return value is DateTime blockedUntil && blockedUntil > DateTime.UtcNow;
        }

        private static void RegisterAttempt(string email)
        {
            string key = ThrottleKey(email);
            int count = (HttpRuntime.Cache[key] as int?) ?? 0;
            count++;

            if (count >= MaxRequests)
            {
                DateTime until = DateTime.UtcNow.Add(ThrottleWindow);
                HttpRuntime.Cache.Insert(key, until, null, until, Cache.NoSlidingExpiration);
            }
            else
            {
                DateTime until = DateTime.UtcNow.Add(ThrottleWindow);
                HttpRuntime.Cache.Insert(key, count, null, until, Cache.NoSlidingExpiration);
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }

        private static void LogSendFailure(string error)
        {
            try
            {
                string directory = HostingEnvironment.MapPath("~/App_Data");
                if (string.IsNullOrEmpty(directory)) return;

                Directory.CreateDirectory(directory);
                File.AppendAllText(
                    Path.Combine(directory, "errors.log"),
                    string.Format("[{0:u}] Password reset email failed: {1}{2}",
                        DateTime.UtcNow, error, Environment.NewLine));
            }
            catch
            {
                // Diagnostics must never break the request.
            }
        }
    }
}
