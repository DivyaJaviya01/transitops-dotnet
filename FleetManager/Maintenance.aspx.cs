using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI.WebControls;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.FleetManager
{
    public partial class Maintenance : ProtectedPage
    {
        [Serializable]
        public class MaintenanceLog
        {
            public int Id { get; set; }
            public int VehicleId { get; set; }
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
                PopulateVehicles();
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
                        Id = Convert.ToInt32(rdr["Id"]),
                        VehicleId = Convert.ToInt32(rdr["VehicleId"]),
                        VehicleName = rdr["VehicleName"].ToString(),
                        Type = rdr["ServiceType"].ToString(),
                        Cost = Convert.ToDouble(rdr["Cost"]),
                        StartDate = Convert.ToDateTime(rdr["StartDate"]),
                        EstimatedCompletionDate = rdr["EstimatedEndDate"] == DBNull.Value
                            ? DateTime.Today
                            : Convert.ToDateTime(rdr["EstimatedEndDate"]),
                        Status = rdr["Status"].ToString()
                    });
                }
            }
            return list;
        }

        private void PopulateVehicles()
        {
            ddlVehicle.Items.Clear();
            ddlVehicle.Items.Add(new ListItem("-- Select Vehicle --", ""));

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT Id, ModelName, RegistrationNumber, Status FROM Vehicles ORDER BY Id DESC", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string text = string.Format("{0} ({1}) - {2}",
                        rdr["ModelName"], rdr["RegistrationNumber"], rdr["Status"]);
                    ddlVehicle.Items.Add(new ListItem(text, rdr["Id"].ToString()));
                }
            }
        }

        private void Reload()
        {
            Session["MaintenanceLogs"] = LoadLogs();
            BindGrid();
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

            PopulateVehicles();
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

            int vehicleId;
            if (!int.TryParse(ddlVehicle.SelectedValue, out vehicleId) || vehicleId <= 0)
            {
                lblModalError.Text = "Please choose a valid vehicle.";
                lblModalError.Visible = true;
                return;
            }

            double cost;
            DateTime startDate, estimatedEnd;
            if (!double.TryParse(txtCost.Text, out cost) || cost < 0 ||
                !DateTime.TryParse(txtStartDate.Text, out startDate) ||
                !DateTime.TryParse(txtEstCompletion.Text, out estimatedEnd))
            {
                lblModalError.Text = "Please enter a valid cost and date range.";
                lblModalError.Visible = true;
                return;
            }

            if (estimatedEnd < startDate)
            {
                lblModalError.Text = "Estimated completion date cannot be before start date.";
                lblModalError.Visible = true;
                return;
            }

            string vehicleName = ddlVehicle.SelectedItem.Text.Split('(')[0].Trim();
            string serviceType = ddlType.SelectedValue;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var transaction = conn.BeginTransaction())
                {
                    using (var cmd = new MySqlCommand(@"
                        INSERT INTO MaintenanceLogs (VehicleId, ServiceType, Cost, StartDate, EstimatedEndDate, Status)
                        VALUES (@vehicleId, @type, @cost, @start, @end, 'Active')", conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        cmd.Parameters.AddWithValue("@type", serviceType);
                        cmd.Parameters.AddWithValue("@cost", cost);
                        cmd.Parameters.AddWithValue("@start", startDate);
                        cmd.Parameters.AddWithValue("@end", estimatedEnd);
                        if (cmd.ExecuteNonQuery() != 1)
                        {
                            transaction.Rollback();
                            lblModalError.Text = "The vehicle could not be placed in maintenance.";
                            lblModalError.Visible = true;
                            return;
                        }
                    }

                    using (var cmd = new MySqlCommand(
                        "UPDATE Vehicles SET Status = 'InShop' WHERE Id = @vehicleId AND Status <> 'InShop'", conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        if (cmd.ExecuteNonQuery() != 1)
                        {
                            transaction.Rollback();
                            lblModalError.Text = "The vehicle could not be placed in maintenance.";
                            lblModalError.Visible = true;
                            return;
                        }
                    }

                    transaction.Commit();
                }
            }
            catch (MySqlException)
            {
                lblModalError.Text = "Could not schedule maintenance. Please try again.";
                lblModalError.Visible = true;
                return;
            }

            pnlModal.Visible = false;
            NotificationHelper.Add(
                "Maintenance Scheduled",
                string.Format("{0} placed In Shop for {1} (Est. {2:MMM dd}).", vehicleName, serviceType, estimatedEnd),
                "Maintenance",
                "FleetManager",
                "~/FleetManager/Maintenance.aspx");

            ShowToast("Vehicle placed in shop for maintenance successfully!", true);
            Reload();
        }

        protected void gvLogs_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            int id;
            if (!int.TryParse(Convert.ToString(e.CommandArgument), out id)) return;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var transaction = conn.BeginTransaction())
                {
                    if (e.CommandName == "CloseLog")
                    {
                        using (var cmd = new MySqlCommand(
                            "UPDATE MaintenanceLogs SET Status = 'Closed', EndDate = NOW() WHERE Id = @id AND Status = 'Active'", conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            if (cmd.ExecuteNonQuery() != 1)
                            {
                                transaction.Rollback();
                                ShowToast("The maintenance log was already changed or the vehicle is still in use.", false);
                                return;
                            }
                        }

                        using (var cmd = new MySqlCommand(@"
                            UPDATE Vehicles SET Status = 'Available'
                            WHERE Id = (SELECT VehicleId FROM MaintenanceLogs WHERE Id = @id)
                              AND Status = 'InShop'
                              AND NOT EXISTS (SELECT 1 FROM MaintenanceLogs WHERE VehicleId = Vehicles.Id AND Status = 'Active' AND Id <> @id)", conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            cmd.ExecuteNonQuery();
                        }

                        transaction.Commit();

                        NotificationHelper.Add(
                            "Maintenance Completed",
                            "A maintenance log was closed and the vehicle returned to Available.",
                            "Maintenance",
                            "FleetManager",
                            "~/FleetManager/Maintenance.aspx");
                        ShowToast("Maintenance completed. Vehicle returned to Available status.", true);
                    }
                    else if (e.CommandName == "DeleteLog")
                    {
                        int vehicleId = 0;
                        string logStatus = string.Empty;
                        using (var selectCmd = new MySqlCommand("SELECT VehicleId, Status FROM MaintenanceLogs WHERE Id = @id FOR UPDATE", conn, transaction))
                        {
                            selectCmd.Parameters.AddWithValue("@id", id);
                            using (var rdr = selectCmd.ExecuteReader())
                            {
                                if (rdr.Read())
                                {
                                    vehicleId = Convert.ToInt32(rdr["VehicleId"]);
                                    logStatus = rdr["Status"].ToString();
                                }
                            }
                        }

                        if (vehicleId == 0) return;

                        using (var cmd = new MySqlCommand("DELETE FROM MaintenanceLogs WHERE Id = @id", conn, transaction))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            if (cmd.ExecuteNonQuery() != 1)
                            {
                                transaction.Rollback();
                                return;
                            }
                        }

                        if (string.Equals(logStatus, "Active", StringComparison.OrdinalIgnoreCase))
                        {
                            int remainingActive = 0;
                            using (var countCmd = new MySqlCommand("SELECT COUNT(*) FROM MaintenanceLogs WHERE VehicleId = @vid AND Status = 'Active'", conn, transaction))
                            {
                                countCmd.Parameters.AddWithValue("@vid", vehicleId);
                                remainingActive = Convert.ToInt32(countCmd.ExecuteScalar());
                            }

                            if (remainingActive == 0)
                            {
                                using (var vehicleCmd = new MySqlCommand("UPDATE Vehicles SET Status = 'Available' WHERE Id = @vid AND Status = 'InShop'", conn, transaction))
                                {
                                    vehicleCmd.Parameters.AddWithValue("@vid", vehicleId);
                                    vehicleCmd.ExecuteNonQuery();
                                }
                            }
                        }

                        transaction.Commit();

                        ShowToast("Maintenance entry deleted.", true);
                    }
                }
            }
            catch (MySqlException)
            {
                ShowToast("Could not update the maintenance log.", false);
                return;
            }

            Reload();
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
