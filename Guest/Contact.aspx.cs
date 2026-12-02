using System;
using System.Web.UI;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;

namespace TransitOPS_net.Guest
{
    public partial class Contact : Page
    {
        private static volatile bool _schemaEnsured;

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                pnlForm.Visible = true;
                pnlSuccess.Visible = false;
                lblError.Visible = false;
            }
        }

        protected void btnSubmit_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            lblError.Visible = false;

            string inquiryName = (txtName.Text ?? string.Empty).Trim();
            string inquiryEmail = (txtEmail.Text ?? string.Empty).Trim();
            string inquiryCompany = (txtCompany.Text ?? string.Empty).Trim();
            string inquirySubject = ddlSubject.SelectedValue;
            string inquiryMessage = (txtMessage.Text ?? string.Empty).Trim();

            if (inquiryMessage.Length > 2000)
            {
                ShowError("Message is too long. Please keep it under 2,000 characters.");
                return;
            }

            try
            {
                EnsureSchema();

                const string sql = @"
                    INSERT INTO ContactMessages (FullName, Email, Company, Subject, Message, CreatedAt)
                    VALUES (@name, @email, @company, @subject, @message, NOW())";

                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@name", Truncate(inquiryName, 150));
                    cmd.Parameters.AddWithValue("@email", Truncate(inquiryEmail, 150));
                    cmd.Parameters.AddWithValue("@company", Truncate(inquiryCompany, 150));
                    cmd.Parameters.AddWithValue("@subject", Truncate(inquirySubject, 100));
                    cmd.Parameters.AddWithValue("@message", inquiryMessage);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception)
            {
                ShowError("Sorry, we could not send your message right now. Please try again.");
                return;
            }

            Session["LastContactInquiry"] = string.Format("{0} ({1}) - {2}", inquiryName, inquiryEmail, inquirySubject);

            pnlForm.Visible = false;
            pnlSuccess.Visible = true;
        }

        private static void EnsureSchema()
        {
            if (_schemaEnsured) return;

            const string ddl = @"
                CREATE TABLE IF NOT EXISTS ContactMessages (
                    Id        INT AUTO_INCREMENT PRIMARY KEY,
                    FullName  VARCHAR(150) NOT NULL,
                    Email     VARCHAR(150) NOT NULL,
                    Company   VARCHAR(150) NULL,
                    Subject   VARCHAR(100) NULL,
                    Message   VARCHAR(2000) NOT NULL,
                    CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_ContactMessages_Created (CreatedAt)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(ddl, conn))
            {
                cmd.ExecuteNonQuery();
            }

            _schemaEnsured = true;
        }

        private static string Truncate(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
