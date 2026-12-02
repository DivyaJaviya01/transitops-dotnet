using System;
using System.Collections.Generic;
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
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM MaintenanceLogs WHERE Status = 'Active'", conn))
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
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Drivers WHERE Status = 'OnTrip'", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) driversOnDuty = Convert.ToInt32(rdr[0]);
            }

            int totalFleet = 0;
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT COUNT(*) FROM Vehicles", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                if (rdr.Read()) totalFleet = Convert.ToInt32(rdr[0]);
            }

            lblActiveVehicles.Text = activeVehicles.ToString();
            lblAvailableVehicles.Text = availableVehicles.ToString();
            lblMaintenance.Text = maintenanceActive.ToString();
            lblActiveTrips.Text = activeTrips.ToString();
            lblPendingTrips.Text = pendingTrips.ToString();
            lblDriversDuty.Text = driversOnDuty.ToString();
            lblUtilization.Text = totalFleet > 0 ? ((double)availableVehicles / totalFleet * 100).ToString("0") + "%" : "0%";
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
