using System;
using System.Web.UI;
using MySql.Data.MySqlClient;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Guest
{
    public partial class ResetPassword : Page
    {
        private string Token
        {
            get { return Request.QueryString["token"] ?? string.Empty; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (IsPostBack) return;

            pnlForm.Visible = false;
            pnlInvalid.Visible = false;
            pnlSuccess.Visible = false;

            bool valid;
            try
            {
                valid = PasswordResetHelper.IsTokenValid(Token);
            }
            catch (MySqlException)
            {
                ShowInvalid();
                return;
            }

            if (valid)
            {
                pnlForm.Visible = true;
            }
            else
            {
                ShowInvalid();
            }
        }

        protected void btnReset_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            lblError.Visible = false;

            string password = txtPassword.Text ?? string.Empty;
            if (password.Length < 8)
            {
                ShowError("Password must be at least 8 characters.");
                return;
            }

            try
            {
                string email;
                if (!PasswordResetHelper.ResetPassword(Token, password, out email))
                {
                    ShowInvalid();
                    return;
                }
            }
            catch (MySqlException)
            {
                ShowError("We could not update your password right now. Please try again.");
                return;
            }

            pnlForm.Visible = false;
            pnlInvalid.Visible = false;
            pnlSuccess.Visible = true;
        }

        private void ShowInvalid()
        {
            pnlForm.Visible = false;
            pnlSuccess.Visible = false;
            pnlInvalid.Visible = true;
        }

        private void ShowError(string message)
        {
            lblError.Text = message;
            lblError.Visible = true;
        }
    }
}
