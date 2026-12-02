using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;
using TransitOPS_net.Helpers;

namespace TransitOPS_net.Admin
{
    public partial class Analytics : ProtectedPage
    {
        protected void Page_Load(object sender, EventArgs e)
        {
            if (!IsPostBack)
            {
                LoadData();
            }
        }

        private void LoadData()
        {
            try
            {
                int totalFleet = Count("SELECT COUNT(*) FROM Vehicles");
                int activeTrips = Count("SELECT COUNT(*) FROM Trips WHERE Status = 'Dispatched'");
                int availableVehicles = Count("SELECT COUNT(*) FROM Vehicles WHERE Status = 'Available'");
                int driverCount = Count("SELECT COUNT(*) FROM Drivers");

                litTotalFleet.Text = totalFleet.ToString();
                litActiveTrips.Text = activeTrips.ToString();
                litUtilization.Text = totalFleet > 0 ? ((double)availableVehicles / totalFleet * 100).ToString("0") : "0";
                litDrivers.Text = driverCount.ToString();

            var script = new StringBuilder();
            script.AppendLine("<script>");
            script.AppendLine("document.addEventListener('DOMContentLoaded', function() {");

            // --- Trips per day, last 14 days (live from Trips.CreatedAt) ---
            var trendLabels = new List<string>();
            var trendValues = new List<string>();
            var counts = new Dictionary<DateTime, int>();

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(@"
                SELECT DATE(CreatedAt) AS Day, COUNT(*) AS Trips
                FROM Trips
                WHERE CreatedAt >= DATE_SUB(CURDATE(), INTERVAL 13 DAY)
                GROUP BY DATE(CreatedAt)", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    counts[Convert.ToDateTime(rdr["Day"]).Date] = Convert.ToInt32(rdr["Trips"]);
                }
            }

            for (int i = 13; i >= 0; i--)
            {
                DateTime day = DateTime.Today.AddDays(-i);
                trendLabels.Add("\"" + day.ToString("MMM d", CultureInfo.InvariantCulture) + "\"");
                trendValues.Add(counts.ContainsKey(day) ? counts[day].ToString() : "0");
            }

            script.AppendLine(@"
                const trendCtx = document.getElementById('trendChart').getContext('2d');
                new Chart(trendCtx, {
                    type: 'line',
                    data: {
                        labels: [" + string.Join(",", trendLabels) + @"],
                        datasets: [{
                            label: 'Trips',
                            data: [" + string.Join(",", trendValues) + @"],
                            borderColor: '#1b4332',
                            backgroundColor: 'rgba(27,67,50,0.1)',
                            borderWidth: 2,
                            fill: true,
                            tension: 0.4
                        }]
                    },
                    options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { y: { beginAtZero: true, ticks: { precision: 0 }, grid: { borderDash: [3, 3] } }, x: { grid: { display: false } } } }
                });
            ");

            // --- Fleet by type (live) ---
            var typeLabels = new List<string>();
            var typeValues = new List<string>();

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT Type, COUNT(*) AS Total FROM Vehicles GROUP BY Type ORDER BY Type", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    typeLabels.Add("\"" + Escape(rdr["Type"].ToString()) + "\"");
                    typeValues.Add(Convert.ToInt32(rdr["Total"]).ToString());
                }
            }

            if (typeLabels.Count == 0)
            {
                typeLabels.Add("\"No data\"");
                typeValues.Add("0");
            }

            script.AppendLine(@"
                const typeCtx = document.getElementById('typeChart').getContext('2d');
                new Chart(typeCtx, {
                    type: 'bar',
                    data: {
                        labels: [" + string.Join(",", typeLabels) + @"],
                        datasets: [{
                            label: 'Vehicles',
                            data: [" + string.Join(",", typeValues) + @"],
                            backgroundColor: ['#1b4332', '#2d6a4f', '#40916c', '#52b788', '#74c69d'],
                            borderRadius: 6
                        }]
                    },
                    options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { display: false } }, scales: { y: { beginAtZero: true, ticks: { precision: 0 }, grid: { borderDash: [3, 3] } }, x: { grid: { display: false } } } }
                });
            ");

            // --- Fleet by status (live) ---
            var statusLabels = new List<string>();
            var statusValues = new List<string>();
            var statusColors = new List<string>();
            var colorMap = new Dictionary<string, string>
            {
                { "Available", "#10b981" },
                { "OnTrip", "#3b82f6" },
                { "InShop", "#f59e0b" },
                { "Retired", "#ef4444" }
            };
            var labelMap = new Dictionary<string, string>
            {
                { "Available", "Available" },
                { "OnTrip", "On Trip" },
                { "InShop", "In Shop" },
                { "Retired", "Retired" }
            };

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand("SELECT Status, COUNT(*) AS Total FROM Vehicles GROUP BY Status ORDER BY Status", conn))
            using (var rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    string status = rdr["Status"].ToString();
                    statusLabels.Add("\"" + Escape(labelMap.ContainsKey(status) ? labelMap[status] : status) + "\"");
                    statusValues.Add(Convert.ToInt32(rdr["Total"]).ToString());
                    statusColors.Add("\"" + (colorMap.ContainsKey(status) ? colorMap[status] : "#94a3b8") + "\"");
                }
            }

            if (statusLabels.Count == 0)
            {
                statusLabels.Add("\"No data\"");
                statusValues.Add("0");
                statusColors.Add("\"#94a3b8\"");
            }

            script.AppendLine(@"
                const statusCtx = document.getElementById('statusChart').getContext('2d');
                new Chart(statusCtx, {
                    type: 'doughnut',
                    data: {
                        labels: [" + string.Join(",", statusLabels) + @"],
                        datasets: [{
                            data: [" + string.Join(",", statusValues) + @"],
                            backgroundColor: [" + string.Join(",", statusColors) + @"],
                            borderWidth: 0
                        }]
                    },
                    options: { responsive: true, maintainAspectRatio: false, cutout: '65%', plugins: { legend: { position: 'right' } } }
                });
            ");

            script.AppendLine("});");
            script.AppendLine("</script>");

            litChartData.Text = script.ToString();
            }
            catch (MySqlException)
            {
                litTotalFleet.Text = "0";
                litActiveTrips.Text = "0";
                litUtilization.Text = "0";
                litDrivers.Text = "0";
                litChartData.Text = string.Empty;
            }
        }

        private static int Count(string sql)
        {
            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(sql, conn))
            {
                object result = cmd.ExecuteScalar();
                return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
            }
        }

        private static string Escape(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
