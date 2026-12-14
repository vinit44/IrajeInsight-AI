
using MySqlConnector;

namespace IrajeInsight.Api.Data;

public class DatabaseConnection
{
    private readonly IConfiguration _configuration;

    public DatabaseConnection(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public MySqlConnection CreateConnection()
    {
        var password = _configuration["Database:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Database password is not configured."
            );
        }

        var builder = new MySqlConnectionStringBuilder
        {
            Server = "127.0.0.1",
            Port = 3306,
            Database = "iraje_insight",
            UserID = "iraje_insight_reader",
            Password = password,
            ConnectionTimeout = 10,
            DefaultCommandTimeout = 15,
            Pooling = true,
            MaximumPoolSize = 10
        };

        return new MySqlConnection(
            builder.ConnectionString
        );
    }
}

