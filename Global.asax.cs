using System;
using System.IO;
using System.Threading;
using System.Web;

namespace TransitOPS_net
{
    public class Global : HttpApplication
    {
        /// <summary>
        /// Last-resort handler: log the exception and send remote users to a
        /// friendly error page instead of the ASP.NET yellow screen.
        /// Local requests keep the detailed error for debugging.
        /// </summary>
        protected void Application_Error(object sender, EventArgs e)
        {
            Exception exception = Server.GetLastError();
            if (exception == null || exception is ThreadAbortException) return;

            LogError(exception);

            if (Request == null || Request.IsLocal) return;

            // Never redirect the error page to itself.
            string current = Request.AppRelativeCurrentExecutionFilePath ?? string.Empty;
            if (current.EndsWith("Error.aspx", StringComparison.OrdinalIgnoreCase))
            {
                Server.ClearError();
                return;
            }

            Server.ClearError();
            Response.Redirect("~/Guest/Error.aspx", false);
            Context.ApplicationInstance.CompleteRequest();
        }

        private static void LogError(Exception exception)
        {
            try
            {
                string directory = Path.Combine(HttpRuntime.AppDomainAppPath, "App_Data");
                Directory.CreateDirectory(directory);

                string line = string.Format(
                    "[{0:u}] {1}{2}{2}",
                    DateTime.UtcNow,
                    exception,
                    Environment.NewLine);

                File.AppendAllText(Path.Combine(directory, "errors.log"), line);
            }
            catch
            {
                // Logging must never mask the original failure.
            }
        }
    }
}
