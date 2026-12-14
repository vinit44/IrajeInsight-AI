
using Microsoft.AspNetCore.Mvc;
using IrajeInsight.Api.Data;
using MySqlConnector;

namespace IrajeInsight.Api.Controllers;

[ApiController]
[Route("api/data-sources")]
public class DataSourcesController : ControllerBase
{
    private readonly DatabaseConnection _database;
    private readonly ILogger<DataSourcesController> _logger;

    public DataSourcesController(
        DatabaseConnection database,
        ILogger<DataSourcesController> logger)
    {
        _database = database;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetDataSources(
        CancellationToken cancellationToken)
    {
        try
        {
            await using var connection =
                _database.CreateConnection();

            await connection.OpenAsync(cancellationToken);

            const string sql = """
                SELECT
                    (SELECT COUNT(*) FROM departments),
                    (SELECT COUNT(*) FROM employees),
                    (SELECT COUNT(*) FROM resources),
                    (SELECT COUNT(*) FROM login_logs),
                    (SELECT COUNT(*) FROM access_sessions),
                    (SELECT COUNT(*) FROM security_events),
                    (SELECT COUNT(*) FROM document_catalog),
                    (SELECT COUNT(*) FROM dataset_metadata),
                    start_inclusive,
                    snapshot_cutoff_exclusive,
                    timezone_name,
                    synthetic
                FROM dataset_metadata
                WHERE snapshot_id = 1
                """;

            await using var command =
                new MySqlCommand(sql, connection);

            await using var reader =
                await command.ExecuteReaderAsync(
                    cancellationToken
                );

            if (!await reader.ReadAsync(cancellationToken))
            {
                return StatusCode(503, new
                {
                    status = "Unavailable",
                    message = "Dataset metadata is missing."
                });
            }

            var sources = new[]
            {
                new {
                    name = "Departments",
                    table = "departments",
                    records = reader.GetInt64(0)
                },
                new {
                    name = "Employees",
                    table = "employees",
                    records = reader.GetInt64(1)
                },
                new {
                    name = "Enterprise Resources",
                    table = "resources",
                    records = reader.GetInt64(2)
                },
                new {
                    name = "Login Logs",
                    table = "login_logs",
                    records = reader.GetInt64(3)
                },
                new {
                    name = "Access Sessions",
                    table = "access_sessions",
                    records = reader.GetInt64(4)
                },
                new {
                    name = "Security Events",
                    table = "security_events",
                    records = reader.GetInt64(5)
                },
                new {
                    name = "Document Catalog",
                    table = "document_catalog",
                    records = reader.GetInt64(6)
                },
                new {
                    name = "Dataset Metadata",
                    table = "dataset_metadata",
                    records = reader.GetInt64(7)
                }
            };

            return Ok(new
            {
                status = "Connected",
                database = "iraje_insight",
                engine = "MySQL",
                accessMode = "Read Only",
                totalTables = sources.Length,
                totalRecords = sources.Sum(s => s.records),
                startDate = reader.GetDateTime(8),
                snapshotCutoff = reader.GetDateTime(9),
                timezone = reader.GetString(10),
                synthetic = reader.GetBoolean(11),
                sources
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(
                "Database request failed: {ErrorType}",
                exception.GetType().Name
            );

            return StatusCode(503, new
            {
                status = "Disconnected",
                message = "Database connection or query failed."
            });
        }
    }
}
