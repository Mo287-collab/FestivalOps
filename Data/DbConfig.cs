using System;

namespace FestivalOps.Data
{
    /// <summary>
    /// Holds the database connection settings in one place. Set
    /// FESTIVAL_DB_CONNECTION to a MySQL connection string before running the app.
    /// The checked-in default contains placeholders, not usable credentials.
    /// </summary>
    public static class DbConfig
    {
        /// <summary>Name of the optional environment variable that overrides the default.</summary>
        public const string EnvironmentVariableName = "FESTIVAL_DB_CONNECTION";

        private const string MampDefault =
            "Server=127.0.0.1; Port=8889; Database=festival_ops; User Id=YOUR_MYSQL_USERNAME; Password=YOUR_MYSQL_PASSWORD;";

        /// <summary>The connection string the application will use.</summary>
        public static string ConnectionString
        {
            get
            {
                string? fromEnvironment = Environment.GetEnvironmentVariable(EnvironmentVariableName);
                return string.IsNullOrWhiteSpace(fromEnvironment) ? MampDefault : fromEnvironment;
            }
        }
    }
}
