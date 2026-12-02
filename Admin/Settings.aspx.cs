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
        }

        protected void chkNotifications_CheckedChanged(object sender, EventArgs e)
        {
            SaveNotificationPreference(chkNotifications.Checked);
            pnlSuccess.Visible = true;
            litSuccessMsg.Text = chkNotifications.Checked
                ? "Notifications enabled."
                : "Notifications preference updated (muted).";
        }

        protected void btnSave_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;

            string fullName = (txtName.Text ?? string.Empty).Trim();
            string email = Session["UserEmail"] as string;
            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(fullName))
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
                catch
                {
                }
            }

            Session["Username"] = fullName;
            Session["UserFullName"] = fullName;
            pnlSuccess.Visible = true;
            litSuccessMsg.Text = string.Format("Preferences for {0} saved successfully!", fullName);
        }

        private void SaveNotificationPreference(bool enabled)
        {
            string email = Session["UserEmail"] as string;
            if (string.IsNullOrWhiteSpace(email)) return;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand("UPDATE Users SET NotificationsEnabled = @enabled WHERE Email = @email", conn))
                {
                    cmd.Parameters.AddWithValue("@enabled", enabled ? 1 : 0);
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }
    }
}
