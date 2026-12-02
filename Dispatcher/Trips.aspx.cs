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
            public double StartOdometerKm { get; set; }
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
                SELECT t.TripCode, t.SourceLocation, t.DestinationLocation, t.CargoWeightKg, t.PlannedKm, t.ActualKm, t.StartOdometerKm, t.Status,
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
                        StartOdometerKm = rdr["StartOdometerKm"] == DBNull.Value ? 0 : Convert.ToDouble(rdr["StartOdometerKm"]),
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
            public double PlannedKm { get; set; }
            public double StartOdometerKm { get; set; }
            public string VehicleStatus { get; set; }
            public double MaxLoadKg { get; set; }
            public string DriverStatus { get; set; }
            public bool LicenseValid { get; set; }
        }

        private static TripState LoadTripState(MySqlConnection conn, MySqlTransaction tx, string code)
        {
            const string query = @"
                SELECT t.Id, t.VehicleId, t.DriverId, t.Status, t.CargoWeightKg, t.PlannedKm,
                       COALESCE(t.StartOdometerKm, v.OdometerKm) AS StartOdometerKm,
                       v.Status AS VehicleStatus, v.MaxLoadKg,
                       d.Status AS DriverStatus, (d.LicenseExpiryDate > CURDATE()) AS LicenseValid
                FROM Trips t
                INNER JOIN Vehicles v ON v.Id = t.VehicleId
                INNER JOIN Drivers d ON d.Id = t.DriverId
                WHERE t.TripCode = @code
                FOR UPDATE";

            using (var cmd = new MySqlCommand(query, conn, tx))
            {
                cmd.Parameters.AddWithValue("@code", code);
                using (var rdr = cmd.ExecuteReader())
                {
                    if (!rdr.Read()) return null;
                    return new TripState
                    {
                        Id = Convert.ToInt32(rdr["Id"]),
                        VehicleId = Convert.ToInt32(rdr["VehicleId"]),
                        DriverId = Convert.ToInt32(rdr["DriverId"]),
                        Status = rdr["Status"].ToString(),
                        CargoWeightKg = Convert.ToDouble(rdr["CargoWeightKg"]),
                        PlannedKm = Convert.ToDouble(rdr["PlannedKm"]),
                        StartOdometerKm = Convert.ToDouble(rdr["StartOdometerKm"]),
                        VehicleStatus = rdr["VehicleStatus"].ToString(),
                        MaxLoadKg = Convert.ToDouble(rdr["MaxLoadKg"]),
                        DriverStatus = rdr["DriverStatus"].ToString(),
                        LicenseValid = Convert.ToBoolean(rdr["LicenseValid"])
                    };
                }
            }
        }

        private static string ValidateAssignment(MySqlConnection conn, MySqlTransaction tx, TripState trip)
        {
            if (trip.VehicleStatus != "Available")
                return "The selected vehicle is not available.";
            if (trip.DriverStatus != "Available")
                return "The selected driver is not available.";
            if (trip.CargoWeightKg > trip.MaxLoadKg)
                return "Cargo weight exceeds the selected vehicle's maximum load.";
            if (!trip.LicenseValid)
                return "The selected driver's license is expired.";

            using (var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM Trips WHERE VehicleId = @vehicleId AND Status = 'Dispatched'", conn, tx))
            {
                cmd.Parameters.AddWithValue("@vehicleId", trip.VehicleId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                    return "The selected vehicle already has an active trip.";
            }

            using (var cmd = new MySqlCommand(
                "SELECT COUNT(*) FROM Trips WHERE DriverId = @driverId AND Status = 'Dispatched'", conn, tx))
            {
                cmd.Parameters.AddWithValue("@driverId", trip.DriverId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
                    return "The selected driver already has an active trip.";
            }

            return null;
        }

        private static TripState LoadAssignment(MySqlConnection conn, MySqlTransaction tx, int vehicleId, int driverId, double cargo)
        {
            const string query = @"
                SELECT v.Id AS VehicleId, d.Id AS DriverId, v.Status AS VehicleStatus, v.MaxLoadKg,
                       d.Status AS DriverStatus, (d.LicenseExpiryDate > CURDATE()) AS LicenseValid
                FROM Vehicles v
                INNER JOIN Drivers d ON d.Id = @driverId
                WHERE v.Id = @vehicleId
                FOR UPDATE";

            using (var cmd = new MySqlCommand(query, conn, tx))
            {
                cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                cmd.Parameters.AddWithValue("@driverId", driverId);
                using (var rdr = cmd.ExecuteReader())
                {
                    if (!rdr.Read()) return null;
                    return new TripState
                    {
                        VehicleId = Convert.ToInt32(rdr["VehicleId"]),
                        DriverId = Convert.ToInt32(rdr["DriverId"]),
                        VehicleStatus = rdr["VehicleStatus"].ToString(),
                        MaxLoadKg = Convert.ToDouble(rdr["MaxLoadKg"]),
                        DriverStatus = rdr["DriverStatus"].ToString(),
                        LicenseValid = Convert.ToBoolean(rdr["LicenseValid"]),
                        CargoWeightKg = cargo
                    };
                }
            }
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

            var displayedTrip = Store.FirstOrDefault(x => x.TripCode == code);

            if (e.CommandName == "OpenComplete")
            {
                OpenCompletionForm(code, displayedTrip);
                return;
            }

            if (e.CommandName != "Dispatch" && e.CommandName != "CancelTrip" && e.CommandName != "DeleteTrip")
                return;

            lblTripError.Visible = false;
            string error = null;
            string notificationTitle = null;
            string notificationMessage = null;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var tx = conn.BeginTransaction())
                {
                    TripState trip = LoadTripState(conn, tx, code);
                    if (trip == null)
                    {
                        error = "Trip was not found.";
                    }
                    else if (e.CommandName == "Dispatch")
                    {
                        if (trip.Status != "Draft")
                            error = "Only draft trips can be dispatched.";
                        else
                            error = ValidateAssignment(conn, tx, trip);

                        if (error == null)
                        {
                            using (var cmd = new MySqlCommand(@"
                                UPDATE Trips
                                SET Status = 'Dispatched', DepartureTime = NOW(), StartOdometerKm = @startOdometer
                                WHERE Id = @id AND Status = 'Draft'", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@startOdometer", trip.StartOdometerKm);
                                cmd.Parameters.AddWithValue("@id", trip.Id);
                                if (cmd.ExecuteNonQuery() != 1)
                                    error = "Trip status changed before dispatch. Refresh and try again.";
                            }

                            if (error == null)
                            {
                                using (var cmd = new MySqlCommand(
                                    "UPDATE Vehicles SET Status = 'OnTrip' WHERE Id = @id AND Status = 'Available'", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@id", trip.VehicleId);
                                    if (cmd.ExecuteNonQuery() != 1)
                                        error = "Vehicle status changed before dispatch. Refresh and try again.";
                                }
                            }

                            if (error == null)
                            {
                                using (var cmd = new MySqlCommand(
                                    "UPDATE Drivers SET Status = 'OnTrip' WHERE Id = @id AND Status = 'Available'", conn, tx))
                                {
                                    cmd.Parameters.AddWithValue("@id", trip.DriverId);
                                    if (cmd.ExecuteNonQuery() != 1)
                                        error = "Driver status changed before dispatch. Refresh and try again.";
                                }
                            }

                            if (error == null)
                            {
                                notificationTitle = "Trip Dispatched";
                                notificationMessage = string.Format("{0} was dispatched.", code);
                            }
                        }
                    }
                    else if (e.CommandName == "CancelTrip")
                    {
                        if (trip.Status != "Draft" && trip.Status != "Dispatched")
                            error = "Only draft or dispatched trips can be cancelled.";

                        if (error == null)
                        {
                            using (var cmd = new MySqlCommand(
                                "UPDATE Trips SET Status = 'Cancelled' WHERE Id = @id AND Status IN ('Draft','Dispatched')", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@id", trip.Id);
                                if (cmd.ExecuteNonQuery() != 1)
                                    error = "Trip status changed before cancellation. Refresh and try again.";
                            }
                        }

                        if (error == null && trip.Status == "Dispatched")
                        {
                            using (var cmd = new MySqlCommand(@"
                                UPDATE Vehicles
                                SET Status = 'Available'
                                WHERE Id = @id AND Status = 'OnTrip'
                                  AND NOT EXISTS (SELECT 1 FROM Trips WHERE VehicleId = @id AND Status = 'Dispatched')", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@id", trip.VehicleId);
                                cmd.ExecuteNonQuery();
                            }

                            using (var cmd = new MySqlCommand(@"
                                UPDATE Drivers
                                SET Status = 'Available'
                                WHERE Id = @id AND Status = 'OnTrip'
                                  AND NOT EXISTS (SELECT 1 FROM Trips WHERE DriverId = @id AND Status = 'Dispatched')", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@id", trip.DriverId);
                                cmd.ExecuteNonQuery();
                            }

                            notificationTitle = "Trip Cancelled";
                            notificationMessage = string.Format("{0} was cancelled.", code);
                        }
                    }
                    else if (e.CommandName == "DeleteTrip")
                    {
                        if (trip.Status != "Draft")
                            error = "Only draft trips can be deleted.";
                        else
                        {
                            using (var cmd = new MySqlCommand(
                                "DELETE FROM Trips WHERE Id = @id AND Status = 'Draft'", conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@id", trip.Id);
                                if (cmd.ExecuteNonQuery() != 1)
                                    error = "Trip could not be deleted. It may have related records.";
                            }
                        }
                    }

                    if (error == null)
                        tx.Commit();
                    else
                        tx.Rollback();
                }
            }
            catch (MySqlException)
            {
                error = "The trip could not be updated because of a database error. Please try again.";
            }

            if (error != null)
            {
                ShowTripError(error);
                Reload();
                return;
            }

            if (notificationTitle != null)
                NotificationHelper.Add(notificationTitle, notificationMessage, "Trip", "Dispatcher", "~/Dispatcher/Trips.aspx");

            Reload();
        }

        private void OpenCompletionForm(string code, Trip displayedTrip)
        {
            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(@"
                    SELECT t.Status, t.PlannedKm, COALESCE(t.StartOdometerKm, v.OdometerKm) AS StartOdometerKm
                    FROM Trips t
                    INNER JOIN Vehicles v ON v.Id = t.VehicleId
                    WHERE t.TripCode = @code", conn))
                {
                    cmd.Parameters.AddWithValue("@code", code);
                    using (var rdr = cmd.ExecuteReader())
                    {
                        if (!rdr.Read() || rdr["Status"].ToString() != "Dispatched")
                        {
                            ShowTripError("Only dispatched trips can be completed.");
                            return;
                        }

                        double startOdometer = Convert.ToDouble(rdr["StartOdometerKm"]);
                        double plannedKm = Convert.ToDouble(rdr["PlannedKm"]);
                        hfTrip.Value = code;
                        txtActualKm.Text = (startOdometer + plannedKm).ToString("F0");
                        txtFuel.Text = "";
                        txtFuelPrice.Text = "";
                        txtActualRevenue.Text = "";
                        pnlComplete.Visible = true;
                    }
                }
            }
            catch (MySqlException)
            {
                ShowTripError("Trip details could not be loaded. Please try again.");
            }
        }

        protected void btnNewTrip_Click(object sender, EventArgs e)
        {
            lblTripError.Visible = false;
            ddlVehicle.Items.Clear();
            ddlVehicle.Items.Add(new ListItem("-- Choose Vehicle --", ""));
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(@"
                SELECT v.Id, v.RegistrationNumber, v.ModelName, v.MaxLoadKg
                FROM Vehicles v
                WHERE v.Status = 'Available'
                  AND NOT EXISTS (SELECT 1 FROM Trips t WHERE t.VehicleId = v.Id AND t.Status = 'Dispatched')
                ORDER BY v.Id", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string vehicleName = rdr["ModelName"].ToString();
                    string registrationNumber = rdr["RegistrationNumber"].ToString();
                    string capacity = Convert.ToDouble(rdr["MaxLoadKg"]).ToString("N0");
                    ddlVehicle.Items.Add(new ListItem(
                        string.Format("{0} ({1}) - {2} kg max", vehicleName, registrationNumber, capacity),
                        rdr["Id"].ToString()));
                }
            }

            ddlDriver.Items.Clear();
            ddlDriver.Items.Add(new ListItem("-- Choose Driver --", ""));
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(@"
                SELECT d.Id, d.FullName
                FROM Drivers d
                WHERE d.Status = 'Available'
                  AND d.LicenseExpiryDate > CURDATE()
                  AND NOT EXISTS (SELECT 1 FROM Trips t WHERE t.DriverId = d.Id AND t.Status = 'Dispatched')
                ORDER BY d.Id", conn))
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
            if (!int.TryParse(ddlVehicle.SelectedValue, out vehicleId) || vehicleId <= 0)
            {
                ShowTripError("Choose an available vehicle.");
                return;
            }
            if (!int.TryParse(ddlDriver.SelectedValue, out driverId) || driverId <= 0)
            {
                ShowTripError("Choose a driver with an available status and valid license.");
                return;
            }

            double cargo, dist, revenue;
            if (!double.TryParse(txtCargo.Text, out cargo) || cargo <= 0 ||
                !double.TryParse(txtDist.Text, out dist) || dist <= 0 ||
                !double.TryParse(txtTripRevenue.Text, out revenue) || revenue < 0)
            {
                ShowTripError("Enter positive cargo and distance values and a valid revenue amount.");
                return;
            }

            string source = txtSource.Text.Trim();
            string destination = txtDest.Text.Trim();
            if (source.Length == 0 || destination.Length == 0 || source.Length > 200 || destination.Length > 200)
            {
                ShowTripError("Source and destination are required and must be 200 characters or fewer.");
                return;
            }

            string code = null;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var tx = conn.BeginTransaction())
                {
                    TripState assignment = LoadAssignment(conn, tx, vehicleId, driverId, cargo);
                    if (assignment == null)
                    {
                        tx.Rollback();
                        ShowTripError("The selected vehicle or driver no longer exists.");
                        return;
                    }

                    string assignmentError = ValidateAssignment(conn, tx, assignment);
                    if (assignmentError != null)
                    {
                        tx.Rollback();
                        ShowTripError(assignmentError);
                        return;
                    }

                    using (var codeCmd = new MySqlCommand(
                        "SELECT COALESCE(MAX(CAST(SUBSTRING(TripCode, 4) AS UNSIGNED)), 1050) + 1 FROM Trips WHERE TripCode LIKE 'TR-%'", conn, tx))
                    {
                        code = "TR-" + Convert.ToInt32(codeCmd.ExecuteScalar());
                    }

                    const string insertSql = @"
                        INSERT INTO Trips (TripCode, SourceLocation, DestinationLocation, CargoWeightKg, PlannedKm, VehicleId, DriverId, FreightRevenue, Status)
                        VALUES (@code, @source, @destination, @cargo, @dist, @vehicleId, @driverId, @revenue, 'Draft')";

                    using (var cmd = new MySqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@code", code);
                        cmd.Parameters.AddWithValue("@source", source);
                        cmd.Parameters.AddWithValue("@destination", destination);
                        cmd.Parameters.AddWithValue("@cargo", cargo);
                        cmd.Parameters.AddWithValue("@dist", dist);
                        cmd.Parameters.AddWithValue("@vehicleId", vehicleId);
                        cmd.Parameters.AddWithValue("@driverId", driverId);
                        cmd.Parameters.AddWithValue("@revenue", revenue);
                        cmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                }
            }
            catch (MySqlException)
            {
                ShowTripError("The trip could not be created. Check the selected resources and try again.");
                return;
            }

            NotificationHelper.Add(
                "New Trip Created",
                string.Format("{0} ({1} -> {2}) created in Draft status.", code, source, destination),
                "Trip",
                "Dispatcher",
                "~/Dispatcher/Trips.aspx");

            txtSource.Text = ""; txtDest.Text = ""; txtCargo.Text = ""; txtDist.Text = ""; txtTripRevenue.Text = "";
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
            double endOdometer, fuel, fuelPrice, revenue;
            if (!double.TryParse(txtActualKm.Text, out endOdometer) ||
                !double.TryParse(txtFuel.Text, out fuel) || fuel <= 0 ||
                !double.TryParse(txtFuelPrice.Text, out fuelPrice) || fuelPrice < 0 ||
                !double.TryParse(txtActualRevenue.Text, out revenue) || revenue < 0)
            {
                ShowTripError("Enter a valid final odometer, positive fuel quantity, and non-negative fuel price and revenue.");
                return;
            }

            string code = hfTrip.Value;
            if (string.IsNullOrWhiteSpace(code))
            {
                ShowTripError("Trip was not found. Refresh and try again.");
                return;
            }

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var tx = conn.BeginTransaction())
                {
                    TripState trip = LoadTripState(conn, tx, code);
                    if (trip == null || trip.Status != "Dispatched")
                    {
                        tx.Rollback();
                        ShowTripError("Only dispatched trips can be completed.");
                        return;
                    }

                    if (endOdometer < trip.StartOdometerKm)
                    {
                        tx.Rollback();
                        ShowTripError("Final odometer cannot be below the trip's starting odometer.");
                        return;
                    }

                    if (trip.VehicleStatus != "OnTrip" && trip.VehicleStatus != "Available")
                    {
                        tx.Rollback();
                        ShowTripError("The assigned vehicle is not in a completable state.");
                        return;
                    }

                    double actualKm = endOdometer - trip.StartOdometerKm;
                    using (var cmd = new MySqlCommand(@"
                        UPDATE Trips
                        SET Status = 'Completed', ActualKm = @actualKm, EndOdometerKm = @endOdometer,
                            FuelConsumedLiters = @fuel, FreightRevenue = @revenue, CompletionTime = NOW()
                        WHERE Id = @id AND Status = 'Dispatched'", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@actualKm", actualKm);
                        cmd.Parameters.AddWithValue("@endOdometer", endOdometer);
                        cmd.Parameters.AddWithValue("@fuel", fuel);
                        cmd.Parameters.AddWithValue("@revenue", revenue);
                        cmd.Parameters.AddWithValue("@id", trip.Id);
                        if (cmd.ExecuteNonQuery() != 1)
                        {
                            tx.Rollback();
                            ShowTripError("Trip status changed before completion. Refresh and try again.");
                            return;
                        }
                    }

                    using (var cmd = new MySqlCommand(@"
                        UPDATE Vehicles
                        SET OdometerKm = @endOdometer,
                            Status = CASE WHEN EXISTS (
                                SELECT 1 FROM Trips WHERE VehicleId = @id AND Status = 'Dispatched'
                            ) THEN 'OnTrip' ELSE 'Available' END
                        WHERE Id = @id AND Status IN ('OnTrip','Available')", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@endOdometer", endOdometer);
                        cmd.Parameters.AddWithValue("@id", trip.VehicleId);
                        if (cmd.ExecuteNonQuery() != 1)
                        {
                            tx.Rollback();
                            ShowTripError("Vehicle status changed before completion. Refresh and try again.");
                            return;
                        }
                    }

                    using (var cmd = new MySqlCommand(@"
                        UPDATE Drivers
                        SET Status = CASE WHEN EXISTS (
                            SELECT 1 FROM Trips WHERE DriverId = @id AND Status = 'Dispatched'
                        ) THEN 'OnTrip' ELSE 'Available' END
                        WHERE Id = @id AND Status IN ('OnTrip','Available')", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", trip.DriverId);
                        if (cmd.ExecuteNonQuery() != 1)
                        {
                            tx.Rollback();
                            ShowTripError("Driver status changed before completion. Refresh and try again.");
                            return;
                        }
                    }

                    using (var cmd = new MySqlCommand(@"
                        INSERT INTO FuelLogs
                            (VehicleId, TripId, Liters, CostPerLiter, TotalCost, OdometerReading, LogDate, GasStation)
                        VALUES (@vehicleId, @tripId, @liters, @price, @cost, @odometer, NOW(), 'Trip completion')", conn, tx))
                    {
                        cmd.Parameters.AddWithValue("@vehicleId", trip.VehicleId);
                        cmd.Parameters.AddWithValue("@tripId", trip.Id);
                        cmd.Parameters.AddWithValue("@liters", fuel);
                        cmd.Parameters.AddWithValue("@price", fuelPrice);
                        cmd.Parameters.AddWithValue("@cost", fuel * fuelPrice);
                        cmd.Parameters.AddWithValue("@odometer", endOdometer);
                        cmd.ExecuteNonQuery();
                    }

                    tx.Commit();
                }

                NotificationHelper.Add(
                    "Trip Completed",
                    string.Format("{0} completed with {1:N0} km and {2:N0} L fuel logged.", code, endOdometer, fuel),
                    "Trip",
                    "Dispatcher",
                    "~/Dispatcher/Trips.aspx");
            }
            catch (MySqlException)
            {
                ShowTripError("The trip could not be completed because of a database error. Please try again.");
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
