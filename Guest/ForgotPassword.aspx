<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="ForgotPassword.aspx.cs" Inherits="TransitOPS_net.Guest.ForgotPassword" %>
<!DOCTYPE html>
<html>
<head runat="server">
    <title>Forgot password - TransitOps</title>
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
        .text-link { display: inline-block; color: #1b4332; font-size: 0.85rem; font-weight: 600; text-decoration: none; }
        .text-link:hover { text-decoration: underline; }
        .back-home { position: absolute; top: 1.25rem; left: 1.5rem; display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem; font-weight: 600; color: #4b5563; text-decoration: none; transition: color 0.2s; }
        .back-home:hover { color: #1b4332; text-decoration: none; }
        .back-home svg { width: 14px; height: 14px; }
        .notice { background: #f0fdf4; border: 1px solid #bbf7d0; color: #166534; border-radius: 10px; padding: 0.85rem 1rem; font-size: 0.85rem; line-height: 1.5; margin-bottom: 1rem; }
        .dev-box { background: #fffbeb; border: 1px dashed #f59e0b; color: #78350f; border-radius: 10px; padding: 0.85rem 1rem; font-size: 0.8rem; line-height: 1.5; margin-bottom: 1rem; word-break: break-word; }
        .dev-box strong { display: block; margin-bottom: 0.25rem; }
        .dev-box a { color: #92400e; font-weight: 700; word-break: break-all; }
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
                        Locked out? We'll send a secure, single-use link so you can choose a new password and get back to your workspace.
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
                    <asp:Panel ID="pnlRequest" runat="server">
                        <h2>Reset your password</h2>
                        <p class="form-subtitle">Enter the email address linked to your account and we'll send you a reset link.</p>

                        <asp:Label ID="lblError" runat="server" ForeColor="#b91c1c" Visible="false" style="display:block; margin-bottom: 15px; text-align: center; font-weight: bold; font-size: 0.85rem;"></asp:Label>

                        <div class="form-group">
                            <label>Email</label>
                            <asp:TextBox ID="txtEmail" runat="server" TextMode="Email" placeholder="example@gmail.com"></asp:TextBox>
                            <asp:RequiredFieldValidator ID="rfvEmail" runat="server" ControlToValidate="txtEmail" ErrorMessage="Email is required." Display="Dynamic" ForeColor="#b91c1c" Font-Size="12px" />
                            <asp:RegularExpressionValidator ID="revEmail" runat="server" ControlToValidate="txtEmail" ValidationExpression="^[\w-\.]+@([\w-]+\.)+[\w-]{2,4}$" ErrorMessage="Enter a valid email address." Display="Dynamic" ForeColor="#b91c1c" Font-Size="12px" />
                        </div>

                        <asp:Button ID="btnSend" runat="server" Text="Send reset link" CssClass="signin-btn" OnClick="btnSend_Click" />
                    </asp:Panel>

                    <asp:Panel ID="pnlSent" runat="server" Visible="false">
                        <h2>Check your email</h2>
                        <p class="form-subtitle">If that address belongs to an account, a password reset link is on its way. The link expires in 30 minutes.</p>

                        <div class="notice">
                            Didn't get it? Check your spam folder, or <a href='<%= ResolveUrl("~/Guest/ForgotPassword.aspx") %>' style="color:#166534; font-weight:700;">try again</a> in a few minutes.
                        </div>

                        <asp:Panel ID="pnlDevLink" runat="server" Visible="false" CssClass="dev-box">
                            <strong>Local test mode</strong>
                            Email delivery is not configured on this machine, so use the reset link below directly:
                            <asp:HyperLink ID="lnkReset" runat="server" />
                        </asp:Panel>

                        <a href="SignIn.aspx" class="text-link">&larr; Back to sign in</a>
                    </asp:Panel>
                </div>

                <div class="auth-watermark">TransitOps</div>
            </div>
        </div>
    </form>
</body>
</html>
