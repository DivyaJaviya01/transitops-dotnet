using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;

namespace TransitOPS_net.FleetManager
{
    public partial class Maintenance : System.Web.UI.Page
    {
        public class MaintenanceLog
        {
            public string Id { get; set; }
            public string VehicleId { get; set; }
            public string VehicleName { get; set; }
            public string Type { get; set; }
            public double Cost { get; set; }
            public DateTime StartDate { get; set; }
            public DateTime EstimatedCompletionDate { get; set; }
            public string Status { get; set; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                Session["MaintenanceLogs"] = LoadLogs();
                BindGrid();
            }
        }

        private List<MaintenanceLog> LoadLogs()
        {
            var list = new List<MaintenanceLog>();
            const string query = @"
                SELECT m.Id, m.VehicleId, v.ModelName AS VehicleName, m.ServiceType, m.Cost, m.StartDate, m.EstimatedEndDate, m.Status
                FROM MaintenanceLogs m
                INNER JOIN Vehicles v ON v.Id = m.VehicleId
                ORDER BY m.StartDate DESC";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    list.Add(new MaintenanceLog
                    {
                        Id = rdr["Id"].ToString(),
                        VehicleId = rdr["VehicleId"].ToString(),
                        VehicleName = rdr["VehicleName"].ToString(),
                        Type = rdr["ServiceType"].ToString(),
                        Cost = Convert.ToDouble(rdr["Cost"]),
                        StartDate = Convert.ToDateTime(rdr["StartDate"]),
                        EstimatedCompletionDate = rdr["EstimatedEndDate"] == null ? DateTime.Now : Convert.ToDateTime(rdr["EstimatedEndDate"]),
                        Status = rdr["Status"].ToString()
                    });
                }
            }
            return list;
        }

        private void BindGrid()
        {
            var logs = Session["MaintenanceLogs"] as List<MaintenanceLog>;
            if (logs == null || logs.Count == 0)
            {
                pnlEmpty.Visible = true;
                pnlTable.Visible = false;
            }
            else
            {
                pnlEmpty.Visible = false;
                pnlTable.Visible = true;
                gvLogs.DataSource = logs;
                gvLogs.DataBind();
            }
        }

        protected void btnOpenModal_Click(object sender, EventArgs e)
        {
            lblToast.Visible = false;
            lblModalError.Visible = false;
            
            ddlVehicle.SelectedIndex = 0;
            ddlType.SelectedIndex = 0;
            txtCost.Text = "";
            txtStartDate.Text = "";
            txtEstCompletion.Text = "";
            
            pnlModal.Visible = true;
        }

        protected void btnCloseModal_Click(object sender, EventArgs e)
        {
            pnlModal.Visible = false;
        }

        protected void btnSubmit_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ddlVehicle.SelectedValue) || 
                string.IsNullOrWhiteSpace(txtCost.Text) || 
                string.IsNullOrWhiteSpace(txtStartDate.Text) || 
                string.IsNullOrWhiteSpace(txtEstCompletion.Text))
            {
                lblModalError.Text = "Please fill in all fields.";
                lblModalError.Visible = true;
                return;
            }

            var logs = Session["MaintenanceLogs"] as List<MaintenanceLog>;
            logs.Add(new MaintenanceLog
            {
                Id = Guid.NewGuid().ToString(),
                VehicleId = ddlVehicle.SelectedValue,
                VehicleName = ddlVehicle.SelectedItem.Text.Split('(')[0].Trim(),
                Type = ddlType.SelectedValue,
                Cost = double.Parse(txtCost.Text),
                StartDate = DateTime.Parse(txtStartDate.Text),
                EstimatedCompletionDate = DateTime.Parse(txtEstCompletion.Text),
                Status = "Active"
            });

            Session["MaintenanceLogs"] = logs;
            pnlModal.Visible = false;
            
            ShowToast("Vehicle placed in shop for maintenance successfully!", true);
            BindGrid();
        }

        protected void gvLogs_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            var logs = Session["MaintenanceLogs"] as List<MaintenanceLog>;
            string id = e.CommandArgument.ToString();
            var log = logs.FirstOrDefault(l => l.Id == id);

            if (log != null)
            {
                if (e.CommandName == "CloseLog")
                {
                    log.Status = "Closed";
                    ShowToast("Maintenance completed. Vehicle returned to Available status.", true);
                }
                else if (e.CommandName == "DeleteLog")
                {
                    logs.Remove(log);
                    ShowToast("Maintenance entry deleted.", true);
                }
                Session["MaintenanceLogs"] = logs;
                BindGrid();
            }
        }

        private void ShowToast(string message, bool isSuccess)
        {
            lblToast.Text = message;
            lblToast.Visible = true;
            if (isSuccess)
            {
                lblToast.Style["border"] = "1px solid #16a34a";
                lblToast.Style["background-color"] = "#f0fdf4";
                lblToast.Style["color"] = "#166534";
            }
            else
            {
                lblToast.Style["border"] = "1px solid #dc2626";
                lblToast.Style["background-color"] = "#fef2f2";
                lblToast.Style["color"] = "#991b1b";
            }
        }
    }
}
