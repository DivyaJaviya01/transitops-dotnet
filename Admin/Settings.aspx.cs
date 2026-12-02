using System;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Admin
{
    public partial class Settings : ProtectedPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                LoadUserData();
            }
        }

        private void LoadUserData()
        {
            string username = Session["UserFullName"] as string ?? Session["Username"] as string ?? "Divya Javiya";
            string email = Session["UserEmail"] as string ?? (username.Replace(" ", "").ToLower() + "@transitops.com");
            string role = Session["UserRole"] as string ?? Session["Role"] as string ?? "Guest";
            bool notificationsEnabled = true;

            if (!string.IsNullOrWhiteSpace(Session["UserEmail"] as string))
            {
                try
                {
                    using (var conn = DBHelper.GetConnection())
                    using (var cmd = new MySqlCommand("SELECT FullName, Role, NotificationsEnabled FROM Users WHERE Email = @email LIMIT 1", conn))
                    {
                        cmd.Parameters.AddWithValue("@email", email);
                        using (var rdr = cmd.ExecuteReader())
                        {
                            if (rdr.Read())
                            {
                                username = rdr["FullName"].ToString();
                                role = rdr["Role"].ToString();
                                notificationsEnabled = Convert.ToBoolean(rdr["NotificationsEnabled"]);
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            txtName.Text = username;
            txtEmail.Text = email;
            lblRole.Text = AuthHelper.FormatRoleName(role);
            chkNotifications.AutoPostBack = true;
            chkNotifications.Checked = notificationsEnabled;

            pnlSuccess.Visible = false;
            pnlError.Visible = false;
        }

        protected void chkNotifications_CheckedChanged(object sender, EventArgs e)
        {
            if (!SaveNotificationPreference(chkNotifications.Checked))
            {
                ShowError("Could not update notification preferences. Please check your database connection.");
                return;
            }

            ShowSuccess(chkNotifications.Checked
                ? "Notifications enabled."
                : "Notifications preference updated (muted).");
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;

            string fullName = (txtName.Text ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(fullName))
            {
                ShowError("Full name is required.");
                return;
            }

            string email = Session["UserEmail"] as string;
            if (!string.IsNullOrWhiteSpace(email))
            {
                try
                {
                    using (var conn = DBHelper.GetConnection())
                    using (var cmd = new MySqlCommand("UPDATE Users SET FullName = @name, NotificationsEnabled = @enabled WHERE Email = @email", conn))
                    {
                        cmd.Parameters.AddWithValue("@name", fullName);
                        cmd.Parameters.AddWithValue("@enabled", chkNotifications.Checked ? 1 : 0);
                        cmd.Parameters.AddWithValue("@email", email);
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (MySqlException)
                {
                    ShowError("Could not save preferences. Please check your database connection.");
                    return;
                }
            }

            Session["Username"] = fullName;
            Session["UserFullName"] = fullName;
            ShowSuccess(string.Format("Preferences for {0} saved successfully!", fullName));
        }

        private bool SaveNotificationPreference(bool enabled)
        {
            string email = Session["UserEmail"] as string;
            if (string.IsNullOrWhiteSpace(email)) return true;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand("UPDATE Users SET NotificationsEnabled = @enabled WHERE Email = @email", conn))
                {
                    cmd.Parameters.AddWithValue("@enabled", enabled ? 1 : 0);
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (MySqlException)
            {
                return false;
            }
        }

        private void ShowSuccess(string message)
        {
            pnlError.Visible = false;
            pnlSuccess.Visible = true;
            litSuccessMsg.Text = message;
        }

        private void ShowError(string message)
        {
            pnlSuccess.Visible = false;
            pnlError.Visible = true;
            litErrorMsg.Text = message;
        }
    }
}
