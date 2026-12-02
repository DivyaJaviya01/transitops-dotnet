using System;
using System.Collections.Generic;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;

namespace TransitOPS_net.Helpers
{
    public class NotificationItem
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string Message { get; set; }
        public string Type { get; set; }
        public string LinkUrl { get; set; }
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }

        public string TimeAgo
        {
            get { return NotificationHelper.FormatTimeAgo(CreatedAt); }
        }

        public string ItemCssClass
        {
            get { return IsRead ? "notification-item" : "notification-item unread"; }
        }

        public string TypeCssClass
        {
            get
            {
                switch (Type)
                {
                    case "Trip": return "notif-type-trip";
                    case "Maintenance": return "notif-type-maintenance";
                    case "Safety": return "notif-type-safety";
                    case "Expense": return "notif-type-expense";
                    default: return "notif-type-system";
                }
            }
        }
    }

    public class NotificationFeed
    {
        public List<NotificationItem> Items { get; set; } = new List<NotificationItem>();
        public int UnreadCount { get; set; }
    }

    /// <summary>
    /// Reads, writes, and marks read persistent notifications in MySQL.
    /// </summary>
    public static class NotificationHelper
    {
        private static volatile bool _schemaEnsured;

        public static void EnsureSchema()
        {
            if (_schemaEnsured) return;

            try
            {
                const string ddl = @"
                    CREATE TABLE IF NOT EXISTS Notifications (
                        Id         INT AUTO_INCREMENT PRIMARY KEY,
                        Title      VARCHAR(150) NOT NULL,
                        Message    VARCHAR(500) NOT NULL,
                        Type       ENUM('Trip','Maintenance','Safety','Expense','System') NOT NULL DEFAULT 'System',
                        TargetRole VARCHAR(50) NULL,
                        LinkUrl    VARCHAR(255) NULL,
                        IsRead     TINYINT(1) NOT NULL DEFAULT 0,
                        CreatedAt  DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        INDEX idx_Notifications_Read_Created (IsRead, CreatedAt),
                        INDEX idx_Notifications_Role (TargetRole)
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(ddl, conn))
                {
                    cmd.ExecuteNonQuery();
                }

                _schemaEnsured = true;
            }
            catch
            {
                // Keep UI resilient if DB is temporarily unreachable
            }
        }

        public static NotificationFeed GetFeed(string userRole, int limit = 15)
        {
            var feed = new NotificationFeed();
            EnsureSchema();

            bool isAdminOrAll = string.IsNullOrWhiteSpace(userRole) ||
                                string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);

            try
            {
                string whereClause = isAdminOrAll
                    ? ""
                    : "WHERE TargetRole IS NULL OR TargetRole = '' OR TargetRole = @role";

                string countSql = "SELECT COUNT(*) FROM Notifications " +
                                  (string.IsNullOrEmpty(whereClause) ? "WHERE IsRead = 0" : whereClause + " AND IsRead = 0");

                string listSql = @"
                    SELECT Id, Title, Message, Type, LinkUrl, IsRead, CreatedAt
                    FROM Notifications " +
                    whereClause + @"
                    ORDER BY IsRead ASC, CreatedAt DESC
                    LIMIT @limit";

                using (var conn = DBHelper.GetConnection())
                {
                    using (var countCmd = new MySqlCommand(countSql, conn))
                    {
                        if (!isAdminOrAll) countCmd.Parameters.AddWithValue("@role", userRole);
                        feed.UnreadCount = Convert.ToInt32(countCmd.ExecuteScalar());
                    }

                    using (var listCmd = new MySqlCommand(listSql, conn))
                    {
                        if (!isAdminOrAll) listCmd.Parameters.AddWithValue("@role", userRole);
                        listCmd.Parameters.AddWithValue("@limit", limit);

                        using (var rdr = listCmd.ExecuteReader())
                        {
                            while (rdr.Read())
                            {
                                feed.Items.Add(new NotificationItem
                                {
                                    Id = Convert.ToInt32(rdr["Id"]),
                                    Title = rdr["Title"].ToString(),
                                    Message = rdr["Message"].ToString(),
                                    Type = rdr["Type"].ToString(),
                                    LinkUrl = rdr["LinkUrl"] == DBNull.Value ? string.Empty : rdr["LinkUrl"].ToString(),
                                    IsRead = Convert.ToBoolean(rdr["IsRead"]),
                                    CreatedAt = Convert.ToDateTime(rdr["CreatedAt"])
                                });
                            }
                        }
                    }
                }
            }
            catch
            {
                // Return empty feed safely if DB fails
            }

            return feed;
        }

        public static void Add(string title, string message, string type = "System", string targetRole = null, string linkUrl = null)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message)) return;
            EnsureSchema();

            string normalizedType = NormalizeType(type);

            try
            {
                const string sql = @"
                    INSERT INTO Notifications (Title, Message, Type, TargetRole, LinkUrl, IsRead, CreatedAt)
                    VALUES (@title, @message, @type, @targetRole, @linkUrl, 0, NOW())";

                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@title", title.Trim());
                    cmd.Parameters.AddWithValue("@message", message.Trim());
                    cmd.Parameters.AddWithValue("@type", normalizedType);
                    cmd.Parameters.AddWithValue("@targetRole", string.IsNullOrWhiteSpace(targetRole) ? (object)DBNull.Value : targetRole.Trim());
                    cmd.Parameters.AddWithValue("@linkUrl", string.IsNullOrWhiteSpace(linkUrl) ? (object)DBNull.Value : linkUrl.Trim());
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
                // Notification logging must never break primary CRUD workflows
            }
        }

        public static void MarkAsRead(int notificationId)
        {
            if (notificationId <= 0) return;

            try
            {
                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand("UPDATE Notifications SET IsRead = 1 WHERE Id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", notificationId);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }

        public static void MarkAllAsRead(string userRole)
        {
            bool isAdminOrAll = string.IsNullOrWhiteSpace(userRole) ||
                                string.Equals(userRole, "Admin", StringComparison.OrdinalIgnoreCase);

            try
            {
                string sql = isAdminOrAll
                    ? "UPDATE Notifications SET IsRead = 1 WHERE IsRead = 0"
                    : "UPDATE Notifications SET IsRead = 1 WHERE IsRead = 0 AND (TargetRole IS NULL OR TargetRole = '' OR TargetRole = @role)";

                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(sql, conn))
                {
                    if (!isAdminOrAll) cmd.Parameters.AddWithValue("@role", userRole);
                    cmd.ExecuteNonQuery();
                }
            }
            catch
            {
            }
        }

        public static string FormatTimeAgo(DateTime createdAt)
        {
            var diff = DateTime.Now - createdAt;
            if (diff.TotalSeconds < 60) return "Just now";
            if (diff.TotalMinutes < 60)
            {
                int mins = (int)diff.TotalMinutes;
                return mins == 1 ? "1 min ago" : mins + " mins ago";
            }
            if (diff.TotalHours < 24)
            {
                int hrs = (int)diff.TotalHours;
                return hrs == 1 ? "1 hr ago" : hrs + " hrs ago";
            }
            if (diff.TotalDays < 7)
            {
                int days = (int)diff.TotalDays;
                return days == 1 ? "1 day ago" : days + " days ago";
            }
            return createdAt.ToString("MMM dd");
        }

        private static string NormalizeType(string type)
        {
            switch (type)
            {
                case "Trip":
                case "Maintenance":
                case "Safety":
                case "Expense":
                case "System":
                    return type;
                default:
                    return "System";
            }
        }
    }
}

