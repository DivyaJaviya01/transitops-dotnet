using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web.UI;
using System.Web.UI.WebControls;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Admin
{
    public partial class Dashboard : ProtectedPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                BindKpis();
                BindRecentTrips();
            }
            BindTripActivityChart();
        }

        protected string TripChartLabels { get; private set; }
        protected string TripChartValues { get; private set; }

        private void BindTripActivityChart()
        {
            var counts = new Dictionary<DateTime, int>();
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(@"
                SELECT DATE(CreatedAt) AS Day, COUNT(*) AS Trips
                FROM Trips
                WHERE CreatedAt >= DATE_SUB(CURDATE(), INTERVAL 6 DAY)
                GROUP BY DATE(CreatedAt)", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                    counts[Convert.ToDateTime(rdr["Day"]).Date] = Convert.ToInt32(rdr["Trips"]);
            }

            var labels = new List<string>();
            var values = new List<string>();
            for (int i = 6; i >= 0; i--)
            {
                DateTime day = DateTime.Today.AddDays(-i);
                labels.Add("'" + day.ToString("ddd, MMM d", CultureInfo.InvariantCulture) + "'");
                values.Add(counts.ContainsKey(day) ? counts[day].ToString(CultureInfo.InvariantCulture) : "0");
            }

            TripChartLabels = string.Join(",", labels);
            TripChartValues = string.Join(",", values);
        }

        private void BindKpis()
        {
            int activeVehicles = 0;
            int availableVehicles = 0;
            int maintenanceActive = 0;
            int activeTrips = 0;
            int pendingTrips = 0;
            int driversOnDuty = 0;

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Vehicles WHERE Status = 'OnTrip'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) activeVehicles = Convert.ToInt32(rdr[0]);
            }

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Vehicles WHERE Status = 'Available'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) availableVehicles = Convert.ToInt32(rdr[0]);
            }

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Vehicles WHERE Status = 'InShop'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) maintenanceActive = Convert.ToInt32(rdr[0]);
            }

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Trips WHERE Status = 'Dispatched'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) activeTrips = Convert.ToInt32(rdr[0]);
            }

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Trips WHERE Status = 'Draft'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) pendingTrips = Convert.ToInt32(rdr[0]);
            }

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Drivers WHERE Status IN ('Available','OnTrip')", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) driversOnDuty = Convert.ToInt32(rdr[0]);
            }

            int dispatchableFleet = 0;
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Vehicles WHERE Status <> 'Retired'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) dispatchableFleet = Convert.ToInt32(rdr[0]);
            }

            lblActiveVehicles.Text = activeVehicles.ToString();
            lblAvailableVehicles.Text = availableVehicles.ToString();
            lblMaintenance.Text = maintenanceActive.ToString();
            lblActiveTrips.Text = activeTrips.ToString();
            lblPendingTrips.Text = pendingTrips.ToString();
            lblDriversDuty.Text = driversOnDuty.ToString();
            lblUtilization.Text = dispatchableFleet > 0
                ? ((double)activeVehicles / dispatchableFleet * 100).ToString("0.0") + "%"
                : "0%";
        }

        private void BindRecentTrips()
        {
            var trips = new List<TripRow>();
            const string query = @"
                SELECT t.TripCode,
                       CONCAT(d.FullName, ' - ', v.ModelName) AS Driver,
                       CONCAT(t.SourceLocation, ' -> ', t.DestinationLocation) AS Route,
                       t.Status,
                       t.DepartureTime
                FROM Trips t
                INNER JOIN Drivers d ON d.Id = t.DriverId
                INNER JOIN Vehicles v ON v.Id = t.VehicleId
                ORDER BY t.CreatedAt DESC
                LIMIT 5";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string status = rdr["Status"].ToString();
                    DateTime departure = DateTime.Now;
                    object depObj = rdr["DepartureTime"];
                    if (depObj != DBNull.Value && depObj != null)
                    {
                        departure = Convert.ToDateTime(depObj);
                    }

                    trips.Add(new TripRow
                    {
                        TripCode = rdr["TripCode"].ToString(),
                        Driver = rdr["Driver"].ToString(),
                        Route = rdr["Route"].ToString(),
                        Status = status,
                        BadgeClass = GetBadgeClass(status),
                        Time = departure.ToString("hh:mm tt")
                    });
                }
            }

            gvRecentTrips.DataSource = trips;
            gvRecentTrips.DataBind();
        }

        private string GetBadgeClass(string status)
        {
            if (status == "Completed") return "completed";
            if (status == "Dispatched") return "in-progress";
            if (status == "Cancelled") return "cancelled";
            return "pending";
        }

        public class TripRow
        {
            public string TripCode { get; set; }
            public string Driver { get; set; }
            public string Route { get; set; }
            public string Status { get; set; }
            public string BadgeClass { get; set; }
            public string Time { get; set; }
        }
    }
}
