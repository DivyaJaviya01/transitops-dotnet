using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Web.UI;
using System.Web.UI.WebControls;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Admin
{
    public partial class Reports : ProtectedPage
    {
        public class Vehicle
        {
            public string RegistrationNumber { get; set; }
            public string Name { get; set; }
            public string Type { get; set; }
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                BindGrid();
            }
        }

        private void BindGrid()
        {
            var vehicles = new List<Vehicle>();
            const string query = "SELECT RegistrationNumber, ModelName AS Name, Type FROM Vehicles ORDER BY Id";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    vehicles.Add(new Vehicle
                    {
                        RegistrationNumber = rdr["RegistrationNumber"].ToString(),
                        Name = rdr["Name"].ToString(),
                        Type = rdr["Type"].ToString()
                    });
                }
            }

            gvVehicles.DataSource = vehicles;
            gvVehicles.DataBind();

            pnlEmpty.Visible = vehicles.Count == 0;
            pnlTable.Visible = vehicles.Count > 0;
        }

        protected void gvVehicles_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            if (!string.Equals(e.CommandName, "AnalyzeVehicle", StringComparison.Ordinal)) return;

            string regNumber = Convert.ToString(e.CommandArgument);
            if (string.IsNullOrWhiteSpace(regNumber)) return;

            ShowVehicleAnalytics(regNumber);
        }

        private void ShowVehicleAnalytics(string regNumber)
        {
            lblSelectedVehicle.Text = regNumber;

            double distance = 0, revenue = 0, liters = 0, fuelCost = 0, maintenanceCost = 0, otherCost = 0, acquisitionCost = 0;

            const string query = @"
                SELECT
                    COALESCE((SELECT SUM(t.ActualKm) FROM Trips t
                              WHERE t.VehicleId = v.Id AND t.Status = 'Completed'), 0) AS Distance,
                    COALESCE((SELECT SUM(t.FreightRevenue) FROM Trips t
                              WHERE t.VehicleId = v.Id AND t.Status = 'Completed'), 0) AS Revenue,
                    COALESCE((SELECT SUM(f.Liters) FROM FuelLogs f WHERE f.VehicleId = v.Id), 0) AS Liters,
                    COALESCE((SELECT SUM(f.TotalCost) FROM FuelLogs f WHERE f.VehicleId = v.Id), 0) AS FuelCost,
                    COALESCE((SELECT SUM(m.Cost) FROM MaintenanceLogs m WHERE m.VehicleId = v.Id), 0) AS MaintenanceCost,
                    COALESCE((SELECT SUM(ex.Amount) FROM Expenses ex WHERE ex.VehicleId = v.Id), 0) AS OtherCost,
                    v.AcquisitionCost
                FROM Vehicles v
                WHERE v.RegistrationNumber = @reg";

            bool loadFailed = false;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@reg", regNumber);
                    using (var rdr = cmd.ExecuteReader())
                    {
                        if (rdr.Read())
                        {
                            distance = Convert.ToDouble(rdr["Distance"]);
                            revenue = Convert.ToDouble(rdr["Revenue"]);
                            liters = Convert.ToDouble(rdr["Liters"]);
                            fuelCost = Convert.ToDouble(rdr["FuelCost"]);
                            maintenanceCost = Convert.ToDouble(rdr["MaintenanceCost"]);
                            otherCost = Convert.ToDouble(rdr["OtherCost"]);
                            acquisitionCost = Convert.ToDouble(rdr["AcquisitionCost"]);
                        }
                    }
                }
            }
            catch (MySqlException)
            {
                loadFailed = true;
            }

            if (loadFailed)
            {
                lblFuel.Text = "0.0";
                lblDistance.Text = "0";
                lblCost.Text = "0";
                lblRevenue.Text = "0";
                lblROI.Text = "0.0";
                lblAnalyticsNote.Text = "Telemetry tables could not be read. Check the database connection and schema.";
                lblAnalyticsNote.Visible = true;
                pnlNoSelection.Visible = false;
                pnlAnalytics.Visible = true;
                return;
            }

            double totalCost = fuelCost + maintenanceCost + otherCost;
            double fuelEfficiency = liters > 0 ? distance / liters : 0;

            double roi = acquisitionCost > 0
                ? ((revenue - (maintenanceCost + fuelCost)) / acquisitionCost) * 100
                : 0;

            lblFuel.Text = fuelEfficiency.ToString("0.0");
            lblDistance.Text = distance.ToString("N0");
            lblCost.Text = totalCost.ToString("N0");
            lblRevenue.Text = revenue.ToString("N0");
            lblROI.Text = roi.ToString("0.0");
            lblROI.ForeColor = System.Drawing.ColorTranslator.FromHtml(roi >= 0 ? "#10b981" : "#b91c1c");

            bool hasActivity = distance > 0 || totalCost > 0 || liters > 0;
            lblAnalyticsNote.Visible = !hasActivity;
            lblAnalyticsNote.Text = "No completed trips, fuel logs, or expenses recorded for this vehicle yet.";

            pnlNoSelection.Visible = false;
            pnlAnalytics.Visible = true;
        }

        protected void btnExport_Click(object sender, EventArgs e)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Registration Number,Vehicle Name,Type,Status,Odometer Km,Acquisition Cost");

            const string query = @"
                SELECT RegistrationNumber, ModelName, Type, Status, OdometerKm, AcquisitionCost
                FROM Vehicles ORDER BY Id";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    sb.AppendLine(string.Join(",",
                        Csv(rdr["RegistrationNumber"]),
                        Csv(rdr["ModelName"]),
                        Csv(rdr["Type"]),
                        Csv(rdr["Status"]),
                        Csv(rdr["OdometerKm"]),
                        Csv(rdr["AcquisitionCost"])));
                }
            }

            Response.Clear();
            Response.Buffer = true;
            Response.AddHeader("content-disposition", "attachment;filename=Fleet_Report.csv");
            Response.Charset = "";
            Response.ContentType = "text/csv";
            Response.Output.Write(sb.ToString());
            Response.Flush();
            Response.End();
        }

        protected void btnExportTrips_Click(object sender, EventArgs e)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Trip Code,Source,Destination,Cargo Weight Kg,Planned Km,Actual Km,Vehicle Registration,Vehicle,Driver,Status,Freight Revenue,Fuel Consumed Liters,Departure Time,Completion Time");

            const string query = @"
                SELECT t.TripCode, t.SourceLocation, t.DestinationLocation, t.CargoWeightKg,
                       t.PlannedKm, t.ActualKm, v.RegistrationNumber, v.ModelName, d.FullName,
                       t.Status, t.FreightRevenue, t.FuelConsumedLiters, t.DepartureTime, t.CompletionTime
                FROM Trips t
                INNER JOIN Vehicles v ON v.Id = t.VehicleId
                INNER JOIN Drivers d ON d.Id = t.DriverId
                ORDER BY t.CreatedAt DESC";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    var values = new object[14];
                    for (int i = 0; i < values.Length; i++)
                        values[i] = rdr.IsDBNull(i) ? string.Empty : rdr.GetValue(i);
                    sb.AppendLine(string.Join(",", Array.ConvertAll(values, Csv)));
                }
            }

            Response.Clear();
            Response.Buffer = true;
            Response.AddHeader("content-disposition", "attachment;filename=Trip_Report.csv");
            Response.Charset = "";
            Response.ContentType = "text/csv";
            Response.Output.Write(sb.ToString());
            Response.Flush();
            Response.End();
        }

        private static string Csv(object value)
        {
            var formattable = value as IFormattable;
            string text = formattable == null
                ? Convert.ToString(value) ?? string.Empty
                : formattable.ToString(null, CultureInfo.InvariantCulture);
            if (text.Contains(",") || text.Contains("\"") || text.Contains("\n") || text.Contains("\r"))
            {
                return "\"" + text.Replace("\"", "\"\"") + "\"";
            }
            return text;
        }
    }
}
