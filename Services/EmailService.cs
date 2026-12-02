using System;
using System.Configuration;
using System.Net;
using System.Net.Mail;

namespace TransitOPS_net.Services
{
    /// <summary>
    /// Thin SMTP wrapper. Configuration lives in Web.config appSettings so the
    /// app can run without a mail server: when SmtpHost is empty, IsConfigured
    /// is false and callers fall back to showing the link locally.
    /// </summary>
    public static class EmailService
    {
        public static bool IsConfigured
        {
            get { return !string.IsNullOrWhiteSpace(ConfigurationManager.AppSettings["SmtpHost"]); }
        }

        public static bool TrySend(string to, string subject, string body, out string error)
        {
            error = null;

            try
            {
                string host = ConfigurationManager.AppSettings["SmtpHost"];
                if (string.IsNullOrWhiteSpace(host))
                {
                    error = "SMTP is not configured.";
                    return false;
                }

                int port;
                if (!int.TryParse(ConfigurationManager.AppSettings["SmtpPort"], out port) || port <= 0)
                {
                    port = 587;
                }

                string user = ConfigurationManager.AppSettings["SmtpUser"];
                string password = ConfigurationManager.AppSettings["SmtpPassword"];
                string from = ConfigurationManager.AppSettings["SmtpFrom"];

                if (string.IsNullOrWhiteSpace(from))
                {
                    from = string.IsNullOrWhiteSpace(user) ? "no-reply@transitops.local" : user;
                }

                bool enableSsl;
                if (!bool.TryParse(ConfigurationManager.AppSettings["SmtpEnableSsl"], out enableSsl))
                {
                    enableSsl = true;
                }

                using (var message = new MailMessage(from, to, subject, body))
                using (var client = new SmtpClient(host, port)
                {
                    EnableSsl = enableSsl,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    Timeout = 15000
                })
                {
                    if (!string.IsNullOrWhiteSpace(user))
                    {
                        client.Credentials = new NetworkCredential(user, password);
                    }

                    client.Send(message);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
