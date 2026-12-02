using System;
using System.Web.UI;

namespace TransitOPS_net
{
    public partial class Site : System.Web.UI.MasterPage
    {
        protected override void OnInit(EventArgs e)
        {
            base.OnInit(e);
            if (Context != null && Context.Session != null)
            {
                Page.ViewStateUserKey = Context.Session.SessionID;
            }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
        }
    }
}
