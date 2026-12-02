using System;
using System.Configuration;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Web.Hosting;
using System.Xml;

namespace TransitOPS_net.Services
{
    /// <summary>
    /// Thin SMTP wrapper for password reset mail.
    ///
    /// Resolution order:
    ///   1. ~/App_Data/mail.config  - local file, gitignored, recommended for real credentials
    ///   2. Web.config appSettings  - SmtpHost/SmtpPort/... (quick local tests)
    ///
    /// When no host is configured the caller falls back to showing the reset
    /// link on the page, so the app runs out of the box without a mail server.
    /// </summary>
    public static class EmailService
    {
        public static bool IsConfigured
        {
            get { return !string.IsNullOrWhiteSpace(ResolveSettings().Host); }
        }

        public static bool TrySend(string to, string subject, string body, out string error)
        {
            error = null;

            try
            {
                MailSettings settings = ResolveSettings();
                if (string.IsNullOrWhiteSpace(settings.Host))
                {
                    error = "SMTP is not configured.";
                    return false;
                }

                string from = settings.From;
                if (string.IsNullOrWhiteSpace(from))
                {
                    from = string.IsNullOrWhiteSpace(settings.User)
                        ? "no-reply@transitops.local"
                        : settings.User;
                }

                using (var message = new MailMessage(from, to, subject, body))
                using (var client = new SmtpClient(settings.Host, settings.Port)
                {
                    EnableSsl = settings.EnableSsl,
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    Timeout = 15000
                })
                {
                    if (!string.IsNullOrWhiteSpace(settings.User))
                    {
                        client.Credentials = new NetworkCredential(settings.User, NormalizePassword(settings.Password));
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

        private static readonly Regex SpacedAppPassword =
            new Regex(@"^[A-Za-z0-9]{4}(?: [A-Za-z0-9]{4}){3}$", RegexOptions.Compiled);

        /// <summary>
        /// Google shows app passwords as four groups of four characters. SMTP
        /// expects them without the spaces, so silently compact that exact
        /// shape and leave every other password untouched.
        /// </summary>
        private static string NormalizePassword(string password)
        {
            if (string.IsNullOrEmpty(password)) return password;

            string trimmed = password.Trim();
            return SpacedAppPassword.IsMatch(trimmed)
                ? trimmed.Replace(" ", string.Empty)
                : trimmed;
        }

        private static MailSettings ResolveSettings()
        {
            var settings = new MailSettings();

            // 1) Local override file. Never committed, so real credentials stay
            //    out of the repository.
            TryApplyLocalOverride(settings);

            // 2) Fallback to Web.config appSettings.
            if (string.IsNullOrWhiteSpace(settings.Host))
            {
                settings.Host = ConfigurationManager.AppSettings["SmtpHost"];
                settings.User = ConfigurationManager.AppSettings["SmtpUser"];
                settings.Password = ConfigurationManager.AppSettings["SmtpPassword"];
                settings.From = ConfigurationManager.AppSettings["SmtpFrom"];

                int port;
                settings.Port = int.TryParse(ConfigurationManager.AppSettings["SmtpPort"], out port) && port > 0
                    ? port
                    : 587;

                bool ssl;
                settings.EnableSsl = !bool.TryParse(ConfigurationManager.AppSettings["SmtpEnableSsl"], out ssl) || ssl;
            }

            return settings;
        }

        private static void TryApplyLocalOverride(MailSettings settings)
        {
            try
            {
                string path = HostingEnvironment.MapPath("~/App_Data/mail.config");
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

                var document = new XmlDocument();
                document.Load(path);

                XmlElement smtp = document.SelectSingleNode("/mailSettings/smtp") as XmlElement;
                if (smtp == null) return;

                settings.Host = smtp.GetAttribute("host");
                settings.User = smtp.GetAttribute("userName");
                settings.Password = smtp.GetAttribute("password");
                settings.From = smtp.GetAttribute("from");

                int port;
                settings.Port = int.TryParse(smtp.GetAttribute("port"), out port) && port > 0 ? port : 587;

                bool ssl;
                settings.EnableSsl = !bool.TryParse(smtp.GetAttribute("enableSsl"), out ssl) || ssl;
            }
            catch
            {
                // A malformed local file must not take sign-in or reset down;
                // fall back to the Web.config values.
            }
        }

        private sealed class MailSettings
        {
            public string Host { get; set; }
            public string User { get; set; }
            public string Password { get; set; }
            public string From { get; set; }
            public int Port { get; set; }
            public bool EnableSsl { get; set; }

            public MailSettings()
            {
                Port = 587;
                EnableSsl = true;
            }
        }
    }
}
