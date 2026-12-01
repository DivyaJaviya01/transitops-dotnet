using MySql.Data.MySqlClient;

namespace TransitOPS_net.Data
{
    public static class DBHelper
    {
        public static MySqlConnection GetConnection()
        {
            var connection = new MySqlConnection("server=127.0.0.1;port=3306;database=transitops;user id=root;password=;");
            connection.Open();
            return connection;
        }
    }
}
