<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ResetPassword.aspx.cs" Inherits="TransitOPS_net.Guest.ResetPassword" %>
<!DOCTYPE html>
<html>
<head runat="server">
    <title>Choose a new password - TransitOps</title>
    <style>
        @import url('https://fonts.googleapis.com/css2?family=Geist:wght@100..900&display=swap');
        body { margin: 0; padding: 0; overflow: hidden; }
        .auth-page { display: flex; height: 100vh; font-family: 'Geist', sans-serif; background-color: #ffffff; }
        .auth-brand-side { flex: 1; display: flex; flex-direction: column; align-items: center; justify-content: center; padding: 1.5rem; position: relative; background-color: #ffffff; }
        .auth-brand-content { display: flex; flex-direction: column; align-items: center; gap: 0.9rem; max-width: 400px; text-align: center; }
        .auth-brand-logo { width: 56px; height: 56px; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 6px -1px rgba(0, 0, 0, 0.1), 0 2px 4px -1px rgba(0, 0, 0, 0.06); }
        .auth-brand-logo img { width: 100%; height: 100%; object-fit: cover; }
        .auth-brand-text h1 { font-family: 'Geist', sans-serif; font-size: 1.9rem; font-weight: 700; color: #111827; margin: 0 0 0.3rem 0; letter-spacing: -0.03em; }
        .auth-brand-text p { font-size: 0.88rem; color: #4b5563; margin: 0; line-height: 1.5; }
        .auth-brand-decoration { width: 64px; height: 2px; background: #1b4332; opacity: 0.35; }
        .auth-brand-footer { position: absolute; bottom: 0.75rem; font-size: 0.65rem; color: #9ca3af; letter-spacing: 0.1em; font-weight: 500; }
        .auth-form-side { flex: 1; display: flex; align-items: center; justify-content: center; padding: 1.25rem; background-color: #ffffff; position: relative; border-left: 1px solid #eef0f2; }
        .auth-form-container { width: 100%; max-width: 420px; }
        .auth-form-container h2 { font-family: 'Geist', sans-serif; font-size: 1.5rem; font-weight: 700; color: #111827; margin: 0 0 0.2rem 0; letter-spacing: -0.03em; }
        .auth-form-container .form-subtitle { color: #4b5563; font-size: 0.82rem; margin: 0 0 1.25rem 0; line-height: 1.5; }
        .form-group { margin-bottom: 0.85rem; text-align: left; }
        .form-group label { display: block; font-size: 0.65rem; font-weight: 700; color: #4b5563; text-transform: uppercase; letter-spacing: 0.1em; margin-bottom: 0.3rem; }
        .form-group input { width: 100%; padding: 0.6rem 0.85rem; border-radius: 8px; border: 1px solid #e2e5e9; background-color: #ffffff; color: #111827; font-size: 0.9rem; outline: none; box-sizing: border-box; transition: border-color 0.2s, box-shadow 0.2s; font-family: 'Geist', sans-serif; }
        .form-group input:focus { border-color: #1b4332; box-shadow: 0 0 0 3px rgba(27, 67, 50, 0.12); }
        .signin-btn { width: 100%; padding: 0.7rem; border-radius: 8px; border: none; background-color: #111827; color: #ffffff; font-weight: 600; font-size: 0.88rem; cursor: pointer; transition: all 0.2s; margin-bottom: 0.85rem; font-family: 'Geist', sans-serif; }
        .signin-btn:hover { background-color: #2a3140; transform: translateY(-1px); box-shadow: 0 4px 12px rgba(17, 24, 39, 0.15); }
        .secondary-btn { width: 100%; padding: 0.7rem; border-radius: 8px; border: 1px solid #e2e5e9; background-color: transparent; color: #111827; font-weight: 600; font-size: 0.88rem; cursor: pointer; transition: all 0.2s; font-family: 'Geist', sans-serif; text-decoration: none; display: block; text-align: center; box-sizing: border-box; }
        .secondary-btn:hover { border-color: #1b4332; color: #1b4332; text-decoration: none; }
        .text-link { display: inline-block; color: #1b4332; font-size: 0.85rem; font-weight: 600; text-decoration: none; }
        .text-link:hover { text-decoration: underline; }
        .back-home { position: absolute; top: 1.25rem; left: 1.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem; font-weight: 600; color: #4b5563; text-decoration: none; transition: color 0.2s; }
        .back-home:hover { color: #1b4332; text-decoration: none; }
        .back-home svg { width: 14px; height: 14px; }
        .notice { background: #f0fdf4; border: 1px solid #bbf7d0; color: #166534; border-radius: 10px; padding: 0.85rem 1rem; font-size: 0.85rem; line-height: 1.5; margin-bottom: 1rem; }
        .notice-error { background: #fef2f2; border: 1px solid #fecaca; color: #991b1b; }
        .auth-watermark { position: absolute; bottom: 1rem; right: 1.5rem; font-size: 0.65rem; color: #1b4332; opacity: 0.25; letter-spacing: 0.05em; font-weight: 500; }
        @media (max-width: 768px) { .auth-page { flex-direction: column; } .auth-brand-side { padding: 3rem 2rem 2rem; border-bottom: 1px solid #eef0f2; } .auth-brand-content { max-width: 100%; } .auth-form-side { padding: 3.5rem 1.5rem 3rem; border-left: none; } }
    </style>
</head>
<body>
    <form id="form1" runat="server">
        <div class="auth-page">
            <div class="auth-brand-side">
                <div class="auth-brand-content">
                    <div class="auth-brand-logo">
                        <img src='<%= ResolveUrl("~/Images/image.png") %>' alt="TransitOps" />
                    </div>
                    <div class="auth-brand-text">
                        <h1>TransitOps</h1>
                        <p>Smart Transport Operations Platform</p>
                    </div>
                    <div class="auth-brand-decoration"></div>
                    <p style="font-size: 0.78rem; color: #9ca3af; line-height: 1.5; margin: 0">
                        Choose a strong password you don't use anywhere else. It must be at least 8 characters long.
                    </p>
                </div>
                <div class="auth-brand-footer">TRANSITOPS &copy; 2026</div>
            </div>

            <div class="auth-form-side">
                <a href='<%= ResolveUrl("~/Guest/SignIn.aspx") %>' class="back-home">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="19" y1="12" x2="5" y2="12"></line><polyline points="12 19 5 12 12 5"></polyline></svg>
                    Back to sign in
                </a>

                <div class="auth-form-container">
                    <asp:Panel ID="pnlForm" runat="server" Visible="false">
                        <h2>Choose a new password</h2>
                        <p class="form-subtitle">Your reset link is valid for 30 minutes and can only be used once.</p>

                        <asp:Label ID="lblError" runat="server" ForeColor="#b91c1c" Visible="false" style="display:block; margin-bottom: 15px; text-align: center; font-weight: bold; font-size: 0.85rem;"></asp:Label>

                        <div class="form-group">
                            <label>New password</label>
                            <asp:TextBox ID="txtPassword" runat="server" TextMode="Password" placeholder="Minimum 8 characters"></asp:TextBox>
                            <asp:RequiredFieldValidator ID="rfvPassword" runat="server" ControlToValidate="txtPassword" ErrorMessage="Password is required." Display="Dynamic" ForeColor="#b91c1c" Font-Size="12px" />
                            <asp:RegularExpressionValidator ID="revPasswordLength" runat="server" ControlToValidate="txtPassword" ValidationExpression="^.{8,}$" ErrorMessage="Password must be at least 8 characters." Display="Dynamic" ForeColor="#b91c1c" Font-Size="12px" />
                        </div>

                        <div class="form-group">
                            <label>Confirm new password</label>
                            <asp:TextBox ID="txtConfirmPassword" runat="server" TextMode="Password" placeholder="Re-enter password"></asp:TextBox>
                            <asp:RequiredFieldValidator ID="rfvConfirm" runat="server" ControlToValidate="txtConfirmPassword" ErrorMessage="Please confirm your password." Display="Dynamic" ForeColor="#b91c1c" Font-Size="12px" />
                            <asp:CompareValidator ID="cvConfirm" runat="server" ControlToValidate="txtConfirmPassword" ControlToCompare="txtPassword" ErrorMessage="Passwords do not match." Display="Dynamic" ForeColor="#b91c1c" Font-Size="12px" />
                        </div>

                        <asp:Button ID="btnReset" runat="server" Text="Update password" CssClass="signin-btn" OnClick="btnReset_Click" />
                    </asp:Panel>

                    <asp:Panel ID="pnlInvalid" runat="server" Visible="false">
                        <h2>This link is no longer valid</h2>
                        <p class="form-subtitle">Reset links expire after 30 minutes and can only be used once.</p>

                        <div class="notice notice-error">
                            Request a fresh link and try again.
                        </div>

                        <a href='<%= ResolveUrl("~/Guest/ForgotPassword.aspx") %>' class="secondary-btn">Request a new link</a>
                    </asp:Panel>

                    <asp:Panel ID="pnlSuccess" runat="server" Visible="false">
                        <h2>Password updated</h2>
                        <p class="form-subtitle">Your password has been changed. You can now sign in with your new credentials.</p>

                        <div class="notice">
                            For your security, this reset link has been used and cannot be reused.
                        </div>

                        <a href='<%= ResolveUrl("~/Guest/SignIn.aspx") %>' class="secondary-btn">Continue to sign in</a>
                    </asp:Panel>
                </div>

                <div class="auth-watermark">TransitOps</div>
            </div>
        </div>
    </form>
</body>
</html>
