using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI;
using System.Web.UI.WebControls;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Dispatcher
{
    public partial class Trips : ProtectedPage
    {
        [Serializable]
        public class Trip
        {
            public string TripCode { get; set; }
            public string Source { get; set; }
            public string Destination { get; set; }
            public double CargoWeightKg { get; set; }
            public double PlannedKm { get; set; }
            public double ActualKm { get; set; }
            public string VehicleName { get; set; }
            public string VehicleReg { get; set; }
            public string DriverName { get; set; }
            public string Status { get; set; }
        }

        private List<Trip> Store
        {
            get
            {
                // Seed from the transitops MySQL database on first access
                if (Session["Trips"] == null)
                {
                    Session["Trips"] = LoadTrips();
                }
                return (List<Trip>)Session["Trips"];
            }
            set { Session["Trips"] = value; }
        }

        private List<Trip> LoadTrips()
        {
            var list = new List<Trip>();
            const string query = @"
                SELECT t.TripCode, t.SourceLocation, t.DestinationLocation, t.CargoWeightKg, t.PlannedKm, t.ActualKm, t.Status,
                       v.ModelName AS VehicleName, v.RegistrationNumber AS VehicleReg, d.FullName AS DriverName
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
                    list.Add(new Trip
                    {
                        TripCode = rdr["TripCode"].ToString(),
                        Source = rdr["SourceLocation"].ToString(),
                        Destination = rdr["DestinationLocation"].ToString(),
                        CargoWeightKg = rdr["CargoWeightKg"] == DBNull.Value ? 0 : Convert.ToDouble(rdr["CargoWeightKg"]),
                        PlannedKm = rdr["PlannedKm"] == DBNull.Value ? 0 : Convert.ToDouble(rdr["PlannedKm"]),
                        ActualKm = rdr["ActualKm"] == DBNull.Value ? 0 : Convert.ToDouble(rdr["ActualKm"]),
                        VehicleName = rdr["VehicleName"].ToString(),
                        VehicleReg = rdr["VehicleReg"].ToString(),
                        DriverName = rdr["DriverName"].ToString(),
                        Status = rdr["Status"].ToString()
                    });
                }
            }
            return list;
        }

        private static List<Trip> Seed()
        {
            return new List<Trip>
            {
                new Trip { TripCode = "TR-1042", Source = "Mumbai", Destination = "Pune", CargoWeightKg = 12000, PlannedKm = 148, ActualKm = 148, VehicleName = "Volvo FH16", VehicleReg = "MH-12-AB-1234", DriverName = "Rahul Verma", Status = "Completed" },
                new Trip { TripCode = "TR-1043", Source = "Delhi", Destination = "Jaipur", CargoWeightKg = 18000, PlannedKm = 265, ActualKm = 265, VehicleName = "Tata Prima 5530", VehicleReg = "MH-12-AB-5678", DriverName = "Arun Sharma", Status = "Completed" },
                new Trip { TripCode = "TR-1044", Source = "Bangalore", Destination = "Chennai", CargoWeightKg = 9000, PlannedKm = 342, ActualKm = 342, VehicleName = "BharatBenz 1214C", VehicleReg = "KA-05-EF-1122", DriverName = "Priya Nair", Status = "Completed" },
                new Trip { TripCode = "TR-1045", Source = "Ahmedabad", Destination = "Surat", CargoWeightKg = 14000, PlannedKm = 250, ActualKm = 250, VehicleName = "Eicher Pro 3015", VehicleReg = "GJ-01-GH-3344", DriverName = "Manoj Kumar", Status = "Completed" },
                new Trip { TripCode = "TR-1046", Source = "Mumbai", Destination = "Goa", CargoWeightKg = 16000, PlannedKm = 580, ActualKm = 580, VehicleName = "Tata Prima 5530", VehicleReg = "MH-12-AB-5678", DriverName = "Arun Sharma", Status = "Completed" },
                new Trip { TripCode = "TR-1047", Source = "Chennai", Destination = "Coimbatore", CargoWeightKg = 3000, PlannedKm = 505, ActualKm = 505, VehicleName = "Force Traveller", VehicleReg = "TN-09-IJ-5566", DriverName = "Suresh Patel", Status = "Completed" },
                new Trip { TripCode = "TR-1048", Source = "Delhi", Destination = "Chandigarh", CargoWeightKg = 11000, PlannedKm = 250, ActualKm = 0, VehicleName = "Volvo FH16", VehicleReg = "MH-12-AB-1234", DriverName = "Rahul Verma", Status = "Dispatched" },
                new Trip { TripCode = "TR-1049", Source = "Mumbai", Destination = "Nagpur", CargoWeightKg = 15000, PlannedKm = 830, ActualKm = 0, VehicleName = "Tata Winger", VehicleReg = "UP-32-KL-7788", DriverName = "Vikram Singh", Status = "Dispatched" },
                new Trip { TripCode = "TR-1050", Source = "Pune", Destination = "Nashik", CargoWeightKg = 7000, PlannedKm = 210, ActualKm = 0, VehicleName = "Eicher Pro 2110", VehicleReg = "GJ-01-RT-3344", DriverName = "Neha Gupta", Status = "Draft" }
            };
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
            var list = Store;
            gvTrips.DataSource = list;
            gvTrips.DataBind();
            lblEmpty.Visible = list.Count == 0;
        }

        private void Reload()
        {
            Store = LoadTrips();
            BindGrid();
        }

        private sealed class TripState
        {
            public int Id { get; set; }
            public int VehicleId { get; set; }
            public int DriverId { get; set; }
            public string Status { get; set; }
            public double CargoWeightKg { get; set; }
            public double StartOdometerKm { get; set; }
            public string VehicleStatus { get; set; }
            public double MaxLoadKg { get; set; }
            public string DriverStatus { get; set; }
            public bool LicenseValid { get; set; }
        }

        private static TripState LoadTripState(MySqlConnection conn, MySqlTransaction transaction, string code)
        {
            const string query = @"
                SELECT t.Id, t.VehicleId, t.DriverId, t.Status, t.CargoWeightKg,
                       COALESCE(t.StartOdometerKm, v.OdometerKm) AS StartOdometerKm,
                       v.Status AS VehicleStatus, v.MaxLoadKg,
                       d.Status AS DriverStatus, (d.LicenseExpiryDate > CURDATE()) AS LicenseValid
                FROM Trips t
                INNER JOIN Vehicles v ON v.Id = t.VehicleId
                INNER JOIN Drivers d ON d.Id = t.DriverId
                WHERE t.TripCode = @code
                FOR UPDATE";

            using (var command = new MySqlCommand(query, conn, transaction))
            {
                command.Parameters.AddWithValue("@code", code);
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read()) return null;
                    return new TripState
                    {
                        Id = Convert.ToInt32(reader["Id"]),
                        VehicleId = Convert.ToInt32(reader["VehicleId"]),
                        DriverId = Convert.ToInt32(reader["DriverId"]),
                        Status = reader["Status"].ToString(),
                        CargoWeightKg = Convert.ToDouble(reader["CargoWeightKg"]),
                        StartOdometerKm = Convert.ToDouble(reader["StartOdometerKm"]),
                        VehicleStatus = reader["VehicleStatus"].ToString(),
                        MaxLoadKg = Convert.ToDouble(reader["MaxLoadKg"]),
                        DriverStatus = reader["DriverStatus"].ToString(),
                        LicenseValid = Convert.ToBoolean(reader["LicenseValid"])
                    };
                }
            }
        }

        private static string ValidateAssignment(MySqlConnection conn, MySqlTransaction transaction, TripState trip)
        {
            if (trip.VehicleStatus != "Available") return "The selected vehicle is not available.";
            if (trip.DriverStatus != "Available") return "The selected driver is not available.";
            if (trip.CargoWeightKg > trip.MaxLoadKg) return "Cargo weight exceeds the selected vehicle's maximum load.";
            if (!trip.LicenseValid) return "The selected driver's license is expired.";

            using (var command = new MySqlCommand(
                "SELECT COUNT(*) FROM Trips WHERE VehicleId = @vehicleId AND Status = 'Dispatched'", conn, transaction))
            {
                command.Parameters.AddWithValue("@vehicleId", trip.VehicleId);
                if (Convert.ToInt32(command.ExecuteScalar()) > 0)
                    return "The selected vehicle already has an active trip.";
            }

            using (var command = new MySqlCommand(
                "SELECT COUNT(*) FROM Trips WHERE DriverId = @driverId AND Status = 'Dispatched'", conn, transaction))
            {
                command.Parameters.AddWithValue("@driverId", trip.DriverId);
                if (Convert.ToInt32(command.ExecuteScalar()) > 0)
                    return "The selected driver already has an active trip.";
            }

            return null;
        }

        private void ShowTripError(string message)
        {
            lblTripError.Text = message;
            lblTripError.Visible = true;
        }

        protected void gvTrips_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            string code = Convert.ToString(e.CommandArgument);
            if (string.IsNullOrWhiteSpace(code)) return;

            var list = Store;
            var t = list.FirstOrDefault(x => x.TripCode == code);
            if (t == null) return;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var transaction = conn.BeginTransaction())
                {
                    if (e.CommandName == "OpenComplete" && t.Status == "Dispatched")
                    {
                        transaction.Commit();
                        hfTrip.Value = code;
                        txtActualKm.Text = t.PlannedKm.ToString("F0");
                        txtFuel.Text = "";
                        pnlComplete.Visible = true;
                        return;
                    }

                    TripState trip = LoadTripState(conn, transaction, code);
                    if (trip == null) return;

                    if (e.CommandName == "Dispatch")
                    {
                        if (trip.Status != "Draft") return;

                        string validationError = ValidateAssignment(conn, transaction, trip);
                        if (validationError != null)
                        {
                            transaction.Rollback();
                            ShowTripError(validationError);
                            return;
                        }

                        using (var command = new MySqlCommand(@"
                            UPDATE Trips
                            SET Status = 'Dispatched', DepartureTime = NOW(), StartOdometerKm = @startOdometer
                            WHERE Id = @id AND Status = 'Draft'", conn, transaction))
                        {
                            command.Parameters.AddWithValue("@startOdometer", trip.StartOdometerKm);
                            command.Parameters.AddWithValue("@id", trip.Id);
                            if (command.ExecuteNonQuery() != 1) return;
                        }

                        using (var command = new MySqlCommand(
                            "UPDATE Vehicles SET Status = 'OnTrip' WHERE Id = @id AND Status = 'Available'", conn, transaction))
                        {
                            command.Parameters.AddWithValue("@id", trip.VehicleId);
                            if (command.ExecuteNonQuery() != 1) return;
                        }

                        using (var command = new MySqlCommand(
                            "UPDATE Drivers SET Status = 'OnTrip' WHERE Id = @id AND Status = 'Available'", conn, transaction))
                        {
                            command.Parameters.AddWithValue("@id", trip.DriverId);
                            if (command.ExecuteNonQuery() != 1) return;
                        }

                        transaction.Commit();
                        NotificationHelper.Add(
                            "Trip Dispatched",
                            string.Format("{0} ({1} -> {2}) dispatched with {3} ({4}).", t.TripCode, t.Source, t.Destination, t.DriverName, t.VehicleName),
                            "Trip", "Dispatcher", "~/Dispatcher/Trips.aspx");
                    }
                    else if (e.CommandName == "CancelTrip")
                    {
                        if (trip.Status != "Draft" && trip.Status != "Dispatched") return;

                        using (var command = new MySqlCommand(
                            "UPDATE Trips SET Status = 'Cancelled' WHERE Id = @id AND Status IN ('Draft', 'Dispatched')", conn, transaction))
                        {
                            command.Parameters.AddWithValue("@id", trip.Id);
                            if (command.ExecuteNonQuery() != 1) return;
                        }

                        if (trip.Status == "Dispatched")
                        {
                            using (var command = new MySqlCommand(@"
                                UPDATE Vehicles SET Status = 'Available'
                                WHERE Id = @id AND Status = 'OnTrip'
                                  AND NOT EXISTS (SELECT 1 FROM Trips WHERE VehicleId = @id AND Status = 'Dispatched')", conn, transaction))
                            {
                                command.Parameters.AddWithValue("@id", trip.VehicleId);
                                command.ExecuteNonQuery();
                            }

                            using (var command = new MySqlCommand(@"
                                UPDATE Drivers SET Status = 'Available'
                                WHERE Id = @id AND Status = 'OnTrip'
                                  AND NOT EXISTS (SELECT 1 FROM Trips WHERE DriverId = @id AND Status = 'Dispatched')", conn, transaction))
                            {
                                command.Parameters.AddWithValue("@id", trip.DriverId);
                                command.ExecuteNonQuery();
                            }
                        }

                        transaction.Commit();
                        NotificationHelper.Add(
                            "Trip Cancelled",
                            string.Format("{0} ({1} -> {2}) was cancelled.", t.TripCode, t.Source, t.Destination),
                            "Trip", "Dispatcher", "~/Dispatcher/Trips.aspx");
                    }
                    else if (e.CommandName == "DeleteTrip" && trip.Status == "Draft")
                    {
                        using (var command = new MySqlCommand(
                            "DELETE FROM Trips WHERE Id = @id AND Status = 'Draft'", conn, transaction))
                        {
                            command.Parameters.AddWithValue("@id", trip.Id);
                            if (command.ExecuteNonQuery() != 1) return;
                        }

                        transaction.Commit();
                    }
                }
            }
            catch (MySqlException ex)
            {
                ShowTripError("Could not update the trip. " + ex.Message);
            }

            Reload();
        }

        protected void btnNewTrip_Click(object sender, EventArgs e)
        {
            ddlVehicle.Items.Clear();
            ddlVehicle.Items.Add(new ListItem("-- Choose Vehicle --", ""));
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT Id, RegistrationNumber, ModelName, Status FROM Vehicles ORDER BY Id DESC", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string vehicleName = rdr["ModelName"].ToString();
                    string registrationNumber = rdr["RegistrationNumber"].ToString();
                    ddlVehicle.Items.Add(new ListItem(vehicleName + " (" + registrationNumber + ")", rdr["Id"].ToString()));
                }
            }

            ddlDriver.Items.Clear();
            ddlDriver.Items.Add(new ListItem("-- Choose Driver --", ""));
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT Id, FullName FROM Drivers ORDER BY Id DESC", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    ddlDriver.Items.Add(new ListItem(rdr["FullName"].ToString(), rdr["Id"].ToString()));
                }
            }

            pnlNew.Visible = true;
        }

        protected void btnCloseNew_Click(object sender, EventArgs e)
        {
            pnlNew.Visible = false;
        }

        protected void btnCreate_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;

            int vehicleId, driverId;
            if (!int.TryParse(ddlVehicle.SelectedValue, out vehicleId) || vehicleId <= 0) return;
            if (!int.TryParse(ddlDriver.SelectedValue, out driverId) || driverId <= 0) return;

            double cargo, dist;
            if (!double.TryParse(txtCargo.Text, out cargo) || cargo <= 0) return;
            if (!double.TryParse(txtDist.Text, out dist) || dist <= 0) return;

            string source = txtSource.Text.Trim();
            string destination = txtDest.Text.Trim();
            string vehicleName = ddlVehicle.SelectedItem.Text.Split(new[] { " (" }, StringSplitOptions.None)[0];
            string driverName = ddlDriver.SelectedItem.Text;
            string code;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var transaction = conn.BeginTransaction())
                {
                    using (var codeCmd = new MySqlCommand(
                        "SELECT COALESCE(MAX(CAST(SUBSTRING(TripCode, 4) AS UNSIGNED)), 1050) + 1 FROM Trips WHERE TripCode LIKE 'TR-%' FOR UPDATE", conn, transaction))
                    {
                        code = "TR-" + Convert.ToInt32(codeCmd.ExecuteScalar());
                    }

                    const string insertSql = @"
                        INSERT INTO Trips (TripCode, SourceLocation, DestinationLocation, CargoWeightKg, PlannedKm, VehicleId, DriverId, Status)
                        VALUES (@code, @source, @destination, @cargo, @dist, @vehicleId, @driverId, 'Draft')";

                    using (var cmd = new MySqlCommand(insertSql, conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@code", code);
                        cmd.Parameters.AddWithValue("@source", source);
                        cmd.Parameters.AddWithValue("@destination", destination);
                        cmd.Parameters.AddWithValue("@cargo", cargo);
                        cmd.Parameters.AddWithValue("@dist", dist);
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        cmd.Parameters.AddWithValue("@driverId", driverId);
                        cmd.ExecuteNonQuery();
                    }

                    transaction.Commit();
                }
            }
            catch (MySqlException ex)
            {
                ShowTripError("Could not create the trip. " + ex.Message);
                return;
            }

            NotificationHelper.Add(
                "New Trip Created",
                string.Format("{0} ({1} -> {2}) created in Draft status for {3}.", code, source, destination, vehicleName),
                "Trip",
                "Dispatcher",
                "~/Dispatcher/Trips.aspx");

            txtSource.Text = ""; txtDest.Text = ""; txtCargo.Text = ""; txtDist.Text = "";
            pnlNew.Visible = false;
            Reload();
        }

        protected void btnCloseComplete_Click(object sender, EventArgs e)
        {
            pnlComplete.Visible = false;
        }

        protected void btnDoComplete_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            double km, fuel;
            if (!double.TryParse(txtActualKm.Text, out km)) return;
            if (!double.TryParse(txtFuel.Text, out fuel)) return;

            string code = hfTrip.Value;
            if (string.IsNullOrWhiteSpace(code)) return;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var transaction = conn.BeginTransaction())
                {
                    TripState trip = LoadTripState(conn, transaction, code);
                    if (trip == null || trip.Status != "Dispatched") return;

                    using (var cmd = new MySqlCommand(@"
                        UPDATE Trips
                        SET Status = 'Completed', ActualKm = @km, FuelConsumedLiters = @fuel, CompletionTime = NOW()
                        WHERE Id = @id AND Status = 'Dispatched'", conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@km", km);
                        cmd.Parameters.AddWithValue("@fuel", fuel);
                        cmd.Parameters.AddWithValue("@id", trip.Id);
                        if (cmd.ExecuteNonQuery() != 1) return;
                    }

                    using (var cmd = new MySqlCommand(@"
                        UPDATE Vehicles
                        SET Status = 'Available', OdometerKm = OdometerKm + @km
                        WHERE Id = @id AND Status = 'OnTrip'", conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@km", km);
                        cmd.Parameters.AddWithValue("@id", trip.VehicleId);
                        if (cmd.ExecuteNonQuery() != 1) return;
                    }

                    using (var cmd = new MySqlCommand(
                        "UPDATE Drivers SET Status = 'Available' WHERE Id = @id AND Status = 'OnTrip'", conn, transaction))
                    {
                        cmd.Parameters.AddWithValue("@id", trip.DriverId);
                        if (cmd.ExecuteNonQuery() != 1) return;
                    }

                    transaction.Commit();
                }

                NotificationHelper.Add(
                    "Trip Completed",
                    string.Format("{0} completed with {1:N0} km and {2:N0} L fuel logged.", code, km, fuel),
                    "Trip",
                    "Dispatcher",
                    "~/Dispatcher/Trips.aspx");
            }
            catch (MySqlException ex)
            {
                ShowTripError("Could not complete the trip. " + ex.Message);
                return;
            }

            pnlComplete.Visible = false;
            hfTrip.Value = string.Empty;
            Reload();
        }

        protected string GetBadgeClass(object status)
        {
            string s = status.ToString();
            if (s == "Completed") return "badge-success";
            if (s == "Dispatched") return "badge-info";
            if (s == "Cancelled") return "badge-danger";
            return "badge-default";
        }

        protected string GetDistanceText(object status, object actual, object planned)
        {
            double a = actual == null ? 0 : Convert.ToDouble(actual);
            double p = planned == null ? 0 : Convert.ToDouble(planned);
            if (status.ToString() == "Completed")
                return a.ToString("N0") + " km (actual)";
            return p.ToString("N0") + " km (planned)";
        }
    }
}
