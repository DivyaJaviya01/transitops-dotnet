<%@ Page Language="C#" %>
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Something went wrong - TransitOps</title>
    <style>
        * { box-sizing: border-box; }
        body {
            margin: 0;
            min-height: 100vh;
            display: flex;
            align-items: center;
            justify-content: center;
            background: #f6f7f4;
            color: #1b2a24;
            font-family: 'Segoe UI', system-ui, -apple-system, sans-serif;
            padding: 24px;
        }
        .card {
            max-width: 520px;
            width: 100%;
            background: #ffffff;
            border: 1px solid #e2e6e1;
            border-radius: 16px;
            padding: 40px 32px;
            text-align: center;
            box-shadow: 0 18px 40px rgba(20, 40, 30, 0.08);
        }
        .mark {
            width: 56px;
            height: 56px;
            border-radius: 50%;
            background: #fef2f2;
            color: #b91c1c;
            display: flex;
            align-items: center;
            justify-content: center;
            margin: 0 auto 18px;
            font-size: 26px;
            font-weight: 700;
        }
        h1 { font-size: 22px; margin: 0 0 10px; }
        p { margin: 0 0 24px; color: #55635c; line-height: 1.55; font-size: 15px; }
        .actions { display: flex; gap: 10px; justify-content: center; flex-wrap: wrap; }
        a {
            display: inline-block;
            padding: 10px 18px;
            border-radius: 8px;
            text-decoration: none;
            font-weight: 600;
            font-size: 14px;
        }
        .primary { background: #1b4332; color: #ffffff; }
        .secondary { background: #eef2ee; color: #1b4332; }
    </style>
</head>
<body>
    <div class="card">
        <div class="mark">!</div>
        <h1>Something went wrong</h1>
        <p>
            We could not complete that request. The issue has been logged.
            Please try again, or head back to a safe page.
        </p>
        <div class="actions">
            <a class="primary" href="SignIn.aspx">Go to Sign In</a>
            <a class="secondary" href="Home.aspx">Back to Home</a>
        </div>
    </div>
</body>
</html>
