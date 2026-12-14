using MySqlConnector;

namespace MobiBoxLite.API.Configuration;

internal static class DatabaseConfiguration
{
    public static string? GetConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MobiBox");
        if (!string.IsNullOrWhiteSpace(connectionString))
            return connectionString;

        var database = configuration.GetSection("Database");
        if (!database.Exists())
            return null;

        return new MySqlConnectionStringBuilder
        {
            Server = Required(database, "Host"),
            Database = Required(database, "Name"),
            UserID = Required(database, "User"),
            Password = Required(database, "Password"),
            DateTimeKind = MySqlDateTimeKind.Utc
        }.ConnectionString;
    }

    private static string Required(IConfigurationSection database, string setting) =>
        database[setting] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Configure Database:{setting} for the MySQL connection.");
}
