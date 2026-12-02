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
            public string Description { get; set; }
            public string ServiceVendor { get; set; }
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
                SELECT m.Id, m.VehicleId, v.ModelName AS VehicleName, m.ServiceType, m.Description, m.ServiceVendor,
                       m.Cost, m.StartDate, m.EstimatedEndDate, m.Status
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
                        Description = rdr["Description"].ToString(),
                        ServiceVendor = rdr["ServiceVendor"] == DBNull.Value ? string.Empty : rdr["ServiceVendor"].ToString(),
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
            using (var cmd = new MySqlCommand(@"
                SELECT v.Id, v.ModelName, v.RegistrationNumber
                FROM Vehicles v
                WHERE v.Status = 'Available'
                  AND NOT EXISTS (SELECT 1 FROM Trips t WHERE t.VehicleId = v.Id AND t.Status = 'Dispatched')
                  AND NOT EXISTS (SELECT 1 FROM MaintenanceLogs m WHERE m.VehicleId = v.Id AND m.Status = 'Active')
                ORDER BY v.Id", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string text = string.Format("{0} ({1})", rdr["ModelName"], rdr["RegistrationNumber"]);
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
            txtDescription.Text = "";
            txtVendor.Text = "";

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
                !DateTime.TryParse(txtEstCompletion.Text, out estimatedEnd) ||
                estimatedEnd.Date < startDate.Date)
            {
                lblModalError.Text = "Please enter a valid cost and ensure the estimated completion is on or after the start date.";
                lblModalError.Visible = true;
                return;
            }

            string vehicleName = ddlVehicle.SelectedItem.Text.Split('(')[0].Trim();
            string serviceType = ddlType.SelectedValue;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var tx = conn.BeginTransaction())
                {
                    using (var check = new MySqlCommand(@"
                        SELECT Status FROM Vehicles WHERE Id = @vehicleId FOR UPDATE", conn, tx))
                    {
                        check.Parameters.AddWithValue("@vehicleId", vehicleId);
                        object status = check.ExecuteScalar();
                        if (status == null || status == DBNull.Value || Convert.ToString(status) != "Available")
                        {
                            tx.Rollback();
                            lblModalError.Text = "Only available vehicles can be scheduled for maintenance.";
                            lblModalError.Visible = true;
                            return;
                        }
                    }

                    using (var check = new MySqlCommand(@"
                        SELECT COUNT(*) FROM Trips WHERE VehicleId = @vehicleId AND Status = 'Dispatched'", conn, tx))
                    {
                        check.Parameters.AddWithValue("@vehicleId", vehicleId);
                        if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                        {
                            tx.Rollback();
                            lblModalError.Text = "A vehicle with an active trip cannot be scheduled for maintenance.";
                            lblModalError.Visible = true;
                            return;
                        }
                    }

                    const string insertSql = @"
                        INSERT INTO MaintenanceLogs
                            (VehicleId, ServiceType, Description, ServiceVendor, Cost, StartDate, EstimatedEndDate, Status)
                        VALUES (@vehicleId, @type, @description, @vendor, @cost, @start, @end, 'Active')";

                    using (var cmd = new MySqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        cmd.Parameters.AddWithValue("@type", serviceType);
                        cmd.Parameters.AddWithValue("@description", (txtDescription.Text ?? string.Empty).Trim());
                        cmd.Parameters.AddWithValue("@vendor", string.IsNullOrWhiteSpace(txtVendor.Text)
                            ? (object)DBNull.Value
                            : txtVendor.Text.Trim());
                        cmd.Parameters.AddWithValue("@cost", cost);
                        cmd.Parameters.AddWithValue("@start", startDate);
                        cmd.Parameters.AddWithValue("@end", estimatedEnd);
                        cmd.ExecuteNonQuery();
                    }

                    using (var cmd = new MySqlCommand(
                        "UPDATE Vehicles SET Status = 'InShop' WHERE Id = @vehicleId AND Status = 'Available'", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        if (cmd.ExecuteNonQuery() != 1)
                        {
                            tx.Rollback();
                            lblModalError.Text = "Vehicle status changed before maintenance could be scheduled. Refresh and try again.";
                            lblModalError.Visible = true;
                            return;
                        }
                    }

                    tx.Commit();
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
            if (e.CommandName != "CloseLog" && e.CommandName != "DeleteLog") return;

            string error = null;
            bool closed = false;
            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var tx = conn.BeginTransaction())
                {
                    int vehicleId;
                    string status;
                    using (var cmd = new MySqlCommand(
                        "SELECT VehicleId, Status FROM MaintenanceLogs WHERE Id = @id FOR UPDATE", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", id);
                        using (var rdr = cmd.ExecuteReader())
                        {
                            if (!rdr.Read())
                            {
                                tx.Rollback();
                                ShowToast("Maintenance log was not found.", false);
                                return;
                            }
                            vehicleId = Convert.ToInt32(rdr["VehicleId"]);
                            status = rdr["Status"].ToString();
                        }
                    }

                    if (e.CommandName == "CloseLog")
                    {
                        if (status != "Active")
                        {
                            tx.Rollback();
                            ShowToast("Only active maintenance logs can be closed.", false);
                            return;
                        }

                        using (var cmd = new MySqlCommand(
                            "UPDATE MaintenanceLogs SET Status = 'Closed', EndDate = NOW() WHERE Id = @id AND Status = 'Active'", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            if (cmd.ExecuteNonQuery() != 1)
                            {
                                tx.Rollback();
                                ShowToast("Maintenance log changed before it could be closed. Refresh and try again.", false);
                                return;
                            }
                        }
                        closed = true;
                    }
                    else if (e.CommandName == "DeleteLog")
                    {
                        if (status != "Active")
                        {
                            tx.Rollback();
                            ShowToast("Only active maintenance logs can be deleted.", false);
                            return;
                        }

                        using (var cmd = new MySqlCommand(
                            "DELETE FROM MaintenanceLogs WHERE Id = @id AND Status = 'Active'", conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            if (cmd.ExecuteNonQuery() != 1)
                            {
                                tx.Rollback();
                                ShowToast("Maintenance log could not be deleted. Refresh and try again.", false);
                                return;
                            }
                        }
                    }

                    using (var cmd = new MySqlCommand(@"
                        UPDATE Vehicles
                        SET Status = 'Available'
                        WHERE Id = @vehicleId AND Status = 'InShop'
                          AND NOT EXISTS (
                              SELECT 1 FROM MaintenanceLogs
                              WHERE VehicleId = @vehicleId AND Status = 'Active'
                          )
                          AND NOT EXISTS (
                              SELECT 1 FROM Trips
                              WHERE VehicleId = @vehicleId AND Status = 'Dispatched'
                          )", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        cmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                }
            }
            catch (MySqlException)
            {
                error = "Could not update the maintenance log because of a database error.";
            }

            if (error != null)
            {
                ShowToast(error, false);
                return;
            }

            if (closed)
            {
                NotificationHelper.Add(
                    "Maintenance Completed",
                    "A maintenance log was closed. The vehicle is available if no other active work remains.",
                    "Maintenance",
                    "FleetManager",
                    "~/FleetManager/Maintenance.aspx");
                ShowToast("Maintenance completed. Vehicle availability was updated.", true);
            }
            else
            {
                ShowToast("Maintenance entry deleted.", true);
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
