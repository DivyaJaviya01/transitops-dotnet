using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.UI;
using System.Web.UI.WebControls;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.FinancialAnalyst
{
    public partial class FuelExpenses : ProtectedPage
    {
        [Serializable]
        public class Expense
        {
            // Composite "F<id>" (FuelLogs) or "E<id>" (Expenses) so edit/delete
            // can never target the wrong table when the two Id sequences overlap.
            public string Id { get; set; }
            public string VehicleName { get; set; }
            public string VehicleReg { get; set; }
            public string Category { get; set; }
            public bool IsFuel { get; set; }
            public string Description { get; set; }
            public DateTime ExpenseDate { get; set; }
            public double Amount { get; set; }
        }

        private List<Expense> Store
        {
            get
            {
                if (Session["Expenses"] == null)
                {
                    Session["Expenses"] = LoadLedger();
                }
                return (List<Expense>)Session["Expenses"];
            }
            set { Session["Expenses"] = value; }
        }

        private List<Expense> LoadLedger()
        {
            var list = new List<Expense>();
            const string query = @"
                SELECT CONCAT('F', f.Id) AS EntryKey, 'Fuel' AS Category,
                       CONCAT(v.ModelName, ' (', v.RegistrationNumber, ')') AS Vehicle,
                       v.RegistrationNumber AS VehicleReg,
                       CONCAT('Diesel fill - ', COALESCE(f.GasStation, '')) AS Description,
                       f.LogDate AS ExpenseDate, f.TotalCost AS Amount
                FROM FuelLogs f
                INNER JOIN Vehicles v ON v.Id = f.VehicleId
                UNION ALL
                SELECT CONCAT('E', e.Id) AS EntryKey, e.Category AS Category,
                       CONCAT(COALESCE(v.ModelName, 'Unassigned'), ' (', COALESCE(v.RegistrationNumber, '-'), ')') AS Vehicle,
                       COALESCE(v.RegistrationNumber, '') AS VehicleReg,
                       COALESCE(e.Description, '-') AS Description,
                       e.ExpenseDate AS ExpenseDate, e.Amount AS Amount
                FROM Expenses e
                LEFT JOIN Vehicles v ON v.Id = e.VehicleId
                ORDER BY ExpenseDate DESC";

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string category = rdr["Category"].ToString();
                    list.Add(new Expense
                    {
                        Id = rdr["EntryKey"].ToString(),
                        VehicleName = rdr["Vehicle"].ToString(),
                        VehicleReg = rdr["VehicleReg"].ToString(),
                        Category = category,
                        IsFuel = category == "Fuel",
                        Description = rdr["Description"].ToString(),
                        ExpenseDate = Convert.ToDateTime(rdr["ExpenseDate"]),
                        Amount = Convert.ToDouble(rdr["Amount"])
                    });
                }
            }
            return list;
        }

        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                FillVehicleLists();
                BindGrid();
                UpdateCalculator();
            }
        }

        private void FillVehicleLists()
        {
            ddlInspect.Items.Clear();
            ddlInspect.Items.Add(new ListItem("-- Select Vehicle to Inspect --", ""));
            ddlFuelVehicle.Items.Clear();
            ddlFuelVehicle.Items.Add(new ListItem("-- Choose Vehicle --", ""));
            ddlExpVehicle.Items.Clear();
            ddlExpVehicle.Items.Add(new ListItem("-- Choose Vehicle --", ""));

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT RegistrationNumber, ModelName FROM Vehicles ORDER BY Id", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string text = rdr["ModelName"].ToString() + " (" + rdr["RegistrationNumber"].ToString() + ")";
                    ddlInspect.Items.Add(new ListItem(text, rdr["RegistrationNumber"].ToString()));
                    ddlFuelVehicle.Items.Add(new ListItem(text, rdr["RegistrationNumber"].ToString()));
                    ddlExpVehicle.Items.Add(new ListItem(text, rdr["RegistrationNumber"].ToString()));
                }
            }
        }

        private void BindGrid()
        {
            var list = Store.OrderByDescending(x => x.ExpenseDate).ToList();
            gvExpenses.DataSource = list;
            gvExpenses.DataBind();
            lblEmpty.Visible = list.Count == 0;
        }

        private void ReloadLedger()
        {
            Session["Expenses"] = LoadLedger();
            BindGrid();
            UpdateCalculator();
        }

        protected void ddlInspect_Changed(object sender, EventArgs e)
        {
            UpdateCalculator();
        }

        private void UpdateCalculator()
        {
            string reg = ddlInspect.SelectedValue;
            if (string.IsNullOrEmpty(reg))
            {
                pnlCost.Visible = false;
                return;
            }
            var rows = Store.Where(x => x.VehicleReg == reg).ToList();
            double fuel = rows.Where(x => x.IsFuel).Sum(x => x.Amount);
            double other = rows.Where(x => !x.IsFuel).Sum(x => x.Amount);
            double maintenance;
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(@"
                SELECT COALESCE(SUM(m.Cost), 0)
                FROM MaintenanceLogs m
                INNER JOIN Vehicles v ON v.Id = m.VehicleId
                WHERE v.RegistrationNumber = @reg", conn))
            {
                cmd.Parameters.AddWithValue("@reg", reg);
                maintenance = Convert.ToDouble(cmd.ExecuteScalar());
            }

            lblFuelSum.Text = fuel.ToString("N0");
            lblExpSum.Text = other.ToString("N0");
            lblMaintenanceSum.Text = maintenance.ToString("N0");
            lblTotalCost.Text = (fuel + other + maintenance).ToString("N0");
            pnlCost.Visible = true;
        }

        protected void gvExpenses_RowCommand(object sender, GridViewCommandEventArgs e)
        {
            string key = Convert.ToString(e.CommandArgument);
            var ex = Store.FirstOrDefault(x => x.Id == key);
            if (ex == null) return;

            if (e.CommandName == "EditExpense")
            {
                SelectValueSafe(ddlExpVehicle, ex.VehicleReg);
                ddlExpVehicle.Enabled = false;
                txtAmount.Text = ex.Amount.ToString("F0");
                if (!ex.IsFuel)
                {
                    SelectValueSafe(ddlCategory, ex.Category);
                }
                txtDesc.Text = ex.Description == "-" ? "" : ex.Description;
                ViewState["EditId"] = ex.Id;
                lblExpenseTitle.Text = ex.IsFuel ? "Edit Fuel Purchase" : "Edit Expense Entry";
                btnSaveExpense.Text = "Update";
                pnlExpense.Visible = true;
            }
            else if (e.CommandName == "DeleteExpense")
            {
                int id;
                if (int.TryParse(key.Substring(1), out id))
                {
                    try
                    {
                        using (var conn = DBHelper.GetConnection())
                        using (var cmd = new MySqlCommand(ex.IsFuel
                            ? "DELETE FROM FuelLogs WHERE Id = @id"
                            : "DELETE FROM Expenses WHERE Id = @id", conn))
                        {
                            cmd.Parameters.AddWithValue("@id", id);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    catch (MySqlException)
                    {
                        // Constraint blocked the delete: keep the row and refresh anyway.
                    }
                }
                ReloadLedger();
            }
        }

        private static void SelectValueSafe(DropDownList list, string value)
        {
            if (list == null) return;
            var match = list.Items.FindByValue(value ?? string.Empty);
            if (match != null)
            {
                list.ClearSelection();
                match.Selected = true;
            }
        }

        protected void btnFuel_Click(object sender, EventArgs e)
        {
            ViewState["EditId"] = null;
            FillVehicleLists();
            ddlFuelVehicle.SelectedIndex = 0;
            txtLiters.Text = "";
            txtFuelCost.Text = "";
            pnlFuel.Visible = true;
        }

        protected void btnCloseFuel_Click(object sender, EventArgs e)
        {
            pnlFuel.Visible = false;
        }

        protected void btnSaveFuel_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            if (string.IsNullOrEmpty(ddlFuelVehicle.SelectedValue)) return;

            double liters, cost;
            if (!double.TryParse(txtLiters.Text, out liters) || liters <= 0) return;
            if (!double.TryParse(txtFuelCost.Text, out cost) || cost < 0) return;

            string reg = ddlFuelVehicle.SelectedValue;

            try
            {
                const string sql = @"
                    INSERT INTO FuelLogs (VehicleId, Liters, TotalCost, LogDate, GasStation)
                    VALUES ((SELECT Id FROM Vehicles WHERE RegistrationNumber = @reg LIMIT 1), @liters, @cost, NOW(), 'Manual entry')";

                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@reg", reg);
                    cmd.Parameters.AddWithValue("@liters", liters);
                    cmd.Parameters.AddWithValue("@cost", cost);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (MySqlException)
            {
                return;
            }

            NotificationHelper.Add(
                "Fuel Purchase Logged",
                string.Format("{0:N0} L logged for {1} (${2:N0}).", liters, reg, cost),
                "Expense",
                "FinancialAnalyst",
                "~/FinancialAnalyst/FuelExpenses.aspx");

            txtLiters.Text = ""; txtFuelCost.Text = "";
            pnlFuel.Visible = false;
            ReloadLedger();
        }

        protected void btnExpense_Click(object sender, EventArgs e)
        {
            ddlExpVehicle.Enabled = true;
            ddlExpVehicle.SelectedIndex = 0;
            txtAmount.Text = ""; txtDesc.Text = "";
            ddlCategory.SelectedIndex = 0;
            ViewState["EditId"] = null;
            lblExpenseTitle.Text = "Record Operational Expense";
            btnSaveExpense.Text = "Record Expense";
            pnlExpense.Visible = true;
        }

        protected void btnCloseExpense_Click(object sender, EventArgs e)
        {
            pnlExpense.Visible = false;
        }

        protected void btnSaveExpense_Click(object sender, EventArgs e)
        {
            if (!Page.IsValid) return;
            double amount;
            if (!double.TryParse(txtAmount.Text, out amount) || amount <= 0) return;

            string description = string.IsNullOrWhiteSpace(txtDesc.Text) ? "-" : txtDesc.Text.Trim();
            string editKey = ViewState["EditId"] as string;

            try
            {
                using (var conn = DBHelper.GetConnection())
                {
                    if (!string.IsNullOrEmpty(editKey))
                    {
                        int id;
                        if (!int.TryParse(editKey.Substring(1), out id)) return;

                        if (editKey[0] == 'F')
                        {
                            // Fuel rows only expose the total cost for editing.
                            using (var cmd = new MySqlCommand(
                                "UPDATE FuelLogs SET TotalCost = @amount WHERE Id = @id", conn))
                            {
                                cmd.Parameters.AddWithValue("@amount", amount);
                                cmd.Parameters.AddWithValue("@id", id);
                                cmd.ExecuteNonQuery();
                            }
                        }
                        else
                        {
                            using (var cmd = new MySqlCommand(@"
                                UPDATE Expenses
                                SET Category = @category, Amount = @amount, Description = @desc
                                WHERE Id = @id", conn))
                            {
                                cmd.Parameters.AddWithValue("@category", ddlCategory.SelectedValue);
                                cmd.Parameters.AddWithValue("@amount", amount);
                                cmd.Parameters.AddWithValue("@desc", description);
                                cmd.Parameters.AddWithValue("@id", id);
                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                    else
                    {
                        if (string.IsNullOrEmpty(ddlExpVehicle.SelectedValue)) return;

                        const string sql = @"
                            INSERT INTO Expenses (VehicleId, Category, Amount, ExpenseDate, Description)
                            VALUES ((SELECT Id FROM Vehicles WHERE RegistrationNumber = @reg LIMIT 1), @category, @amount, NOW(), @desc)";

                        using (var cmd = new MySqlCommand(sql, conn))
                        {
                            cmd.Parameters.AddWithValue("@reg", ddlExpVehicle.SelectedValue);
                            cmd.Parameters.AddWithValue("@category", ddlCategory.SelectedValue);
                            cmd.Parameters.AddWithValue("@amount", amount);
                            cmd.Parameters.AddWithValue("@desc", description);
                            cmd.ExecuteNonQuery();
                        }

                        NotificationHelper.Add(
                            "Expense Recorded",
                            string.Format("{0} expense of ${1:N0} recorded for {2}.", ddlCategory.SelectedValue, amount, ddlExpVehicle.SelectedValue),
                            "Expense",
                            "FinancialAnalyst",
                            "~/FinancialAnalyst/FuelExpenses.aspx");
                    }
                }
            }
            catch (MySqlException)
            {
                return;
            }

            ViewState["EditId"] = null;
            txtAmount.Text = ""; txtDesc.Text = "";
            pnlExpense.Visible = false;
            ReloadLedger();
        }
    }
}
