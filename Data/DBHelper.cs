using System.Configuration;
using MySql.Data.MySqlClient;

namespace TransitOPS_net.Data
{
    public static class DBHelper
    {
        private const string FallbackConnectionString =
            "server=127.0.0.1;port=3306;database=transitops;user id=root;password=;";

        public static MySqlConnection GetConnection()
        {
            var setting = ConfigurationManager.ConnectionStrings["TransitOpsDB"];
            string connectionString = setting != null && !string.IsNullOrWhiteSpace(setting.ConnectionString)
                ? setting.ConnectionString
                : FallbackConnectionString;

            var connection = new MySqlConnection(connectionString);
            connection.Open();
            return connection;
        }
    }
}
