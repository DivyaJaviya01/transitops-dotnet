using System;
using System.Web.UI;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Guest
{
    public partial class SignUp : System.Web.UI.Page
    {
        // Self-registration may pick any application role. Keep this list in sync
        // with the options in SignUp.aspx and with AuthHelper.RolePages.
        private static readonly string[] AllowedRoles =
        {
            "FleetManager", "Dispatcher", "SafetyOfficer", "FinancialAnalyst", "Admin"
        };

        protected void Page_Load(object sender, EventArgs e)
        {
        }

        protected void btnSignUp_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            lblError.Visible = false;
            lblSuccess.Visible = false;

            string fullName = (txtName.Text ?? string.Empty).Trim();
            string email = (txtEmail.Text ?? string.Empty).Trim().ToLowerInvariant();
            string password = txtPassword.Text ?? string.Empty;
            string role = ddlRole.SelectedValue;

            if (fullName.Length == 0)
            {
                ShowError("Full Name is required.");
                return;
            }

            if (email.Length == 0 || !email.Contains("@") || !email.Contains("."))
            {
                ShowError("A valid Email is required.");
                return;
            }

            if (fullName.Length > 150 || email.Length > 150)
            {
                ShowError("Full Name and Email must be 150 characters or fewer.");
                return;
            }

            if (password.Length < 8)
            {
                ShowError("Password must be at least 8 characters.");
                return;
            }

            if (password != (txtConfirmPassword.Text ?? string.Empty))
            {
                ShowError("Passwords do not match.");
                return;
            }

            if (!IsAllowedRole(role))
            {
                ShowError("Please select a role.");
                return;
            }

            try
            {
                if (EmailExists(email))
                {
                    ShowError("An account with this email already exists.");
                    return;
                }

                InsertUser(fullName, email, PasswordHelper.Hash(password), role);

                ClearForm();
                lblSuccess.Text = "Account created successfully! You can now sign in.";
                lblSuccess.Visible = true;
            }
            catch (MySqlException ex) when (ex.Number == 1062) // duplicate key on uq_Users_Email
            {
                ShowError("An account with this email already exists.");
            }
            catch (MySqlException)
            {
                ShowError("Could not create the account. Please try again.");
            }
        }

        private static bool EmailExists(string email)
        {
            const string sql = "SELECT COUNT(*) FROM Users WHERE Email = @email";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@email", email);
                object result = cmd.ExecuteScalar();
                return result != null && result != DBNull.Value && Convert.ToInt32(result) > 0;
            }
        }

        private static void InsertUser(string fullName, string email, string passwordHash, string role)
        {
            const string sql =
                "INSERT INTO Users (FullName, Email, PasswordHash, Role) VALUES (@fullName, @email, @passwordHash, @role)";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@fullName", fullName);
                cmd.Parameters.AddWithValue("@email", email);
                cmd.Parameters.AddWithValue("@passwordHash", passwordHash);
                cmd.Parameters.AddWithValue("@role", role);
                cmd.ExecuteNonQuery();
            }
        }

        private static bool IsAllowedRole(string role)
        {
            foreach (string allowed in AllowedRoles)
            {
                if (string.Equals(allowed, role, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private void ClearForm()
        {
            txtName.Text = string.Empty;
            txtEmail.Text = string.Empty;
            txtPassword.Text = string.Empty;
            txtConfirmPassword.Text = string.Empty;
            ddlRole.SelectedIndex = 0;
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
