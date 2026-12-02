using System;
using System.Configuration;
using MySql.Data.MySqlClient;

namespace TransitOPS_net.Data
{
    public static class DBHelper
    {
        private const string FallbackConnectionString =
            "server=127.0.0.1;port=3306;database=transitops;user id=root;password=;characterset=utf8mb4;";

        public static MySqlConnection GetConnection()
        {
            var setting = ConfigurationManager.ConnectionStrings["TransitOpsDB"];
            string connectionString = setting != null && !string.IsNullOrWhiteSpace(setting.ConnectionString)
                ? setting.ConnectionString
                : FallbackConnectionString;

            string environmentPassword = Environment.GetEnvironmentVariable("TRANSITOPS_DB_PASSWORD");
            if (!string.IsNullOrEmpty(environmentPassword))
            {
                var connectionBuilder = new MySqlConnectionStringBuilder(connectionString)
                {
                    Password = environmentPassword
                };
                connectionString = connectionBuilder.ConnectionString;
            }

            var connection = new MySqlConnection(connectionString);
            connection.Open();
            return connection;
        }
    }
}
