using System.Net;
using System.Text.RegularExpressions;
using IrajeInsight.Api.Data;
using IrajeInsight.Api.Services.Documents;
using IrajeInsight.Api.Services.Intelligence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using MySqlConnector;

namespace IrajeInsight.Api.Controllers;

[ApiController]
[Route("api/discovery")]
public sealed class DiscoveryController(QueryCompiler compiler, DatabaseConnection database,
    DocumentSearch documents, IMemoryCache cache) : ControllerBase
{
    // Explicitly registered non-personal categorical fields only. No user-provided SQL.
    private static readonly (string Field, string Sql)[] ValueQueries =
    [
        ("department.name", "SELECT DISTINCT name FROM departments ORDER BY name LIMIT 40"),
        ("department.location", "SELECT DISTINCT location FROM departments ORDER BY location LIMIT 40"),
        ("employee.designation", "SELECT DISTINCT designation FROM employees ORDER BY designation LIMIT 40"),
        ("login.device", "SELECT DISTINCT device FROM login_logs ORDER BY device LIMIT 40"),
        ("resource.type", "SELECT DISTINCT resource_type FROM resources ORDER BY resource_type LIMIT 40"),
        ("security.type", "SELECT DISTINCT event_type FROM security_events ORDER BY event_type LIMIT 40")
    ];
    private static readonly Regex SafeValue = new(@"^[\p{L}\p{N}][\p{L}\p{N} /&_.()-]{0,59}$", RegexOptions.CultureInvariant);
    private static readonly Regex Word = new(@"\b[a-zA-Z]{4,24}\b", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Stop = new("about above across after again against almost already also always among another available because before below between company could data dataset demo during each enterprise every example fictional first from have information into irajeinsight itself just last like many may might more most must need never next number only other over part policy provided report reports records same should since snapshot some source stored such than that their them then there these they this those through time under until upon used user users using very when where which while will with within without would your".Split(' '), StringComparer.Ordinal);

    [HttpGet]
    public async Task<IActionResult> Catalog(CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (ip is null || !IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip)) return NotFound();
        // Cached only for this loopback-only synthetic demo. Production requires per-principal access control.
        var values = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string valueStatus = "unavailable";
        try
        {
            if (cache.TryGetValue("discovery-v1-values", out Dictionary<string, string[]>? cached) && cached is not null)
            { values = cached; valueStatus = "available"; }
            else
            {
                await using var connection = database.CreateConnection();
                await connection.OpenAsync(ct);
                await using (var check = new MySqlCommand("SELECT synthetic FROM dataset_metadata WHERE snapshot_id = 1", connection))
                {
                    var synthetic = await check.ExecuteScalarAsync(ct);
                    if (synthetic is null || synthetic is DBNull || !Convert.ToBoolean(synthetic)) return NotFound();
                }
                foreach (var (field, sql) in ValueQueries)
                {
                    await using var command = new MySqlCommand(sql, connection) { CommandTimeout = 3 };
                    await using var reader = await command.ExecuteReaderAsync(ct);
                    var items = new List<string>();
                    while (await reader.ReadAsync(ct))
                        if (!reader.IsDBNull(0) && SafeValue.IsMatch(reader.GetString(0))) items.Add(reader.GetString(0));
                    values[field] = items.ToArray();
                }
                cache.Set("discovery-v1-values", values, TimeSpan.FromMinutes(5));
                valueStatus = "available";
            }
        }
        catch (Exception ex) when (ex is MySqlException or InvalidOperationException or TimeoutException)
        { values.Clear(); }

        // Bounded vocabulary from current synthetic indexed content. No raw chunks or paths returned.
        // Avoid publishing document vocabulary when the synthetic database could not be verified.
        var vocabulary = new Dictionary<int, string[]>();
        string documentStatus = "unavailable";
        if (valueStatus == "available")
        {
            try
            {
                var index = documents.Load();
                if (cache.TryGetValue("discovery-v1-doc-" + index.Revision, out Dictionary<int, string[]>? existing) && existing is not null)
                    vocabulary = existing;
                else
                {
                    foreach (var group in index.Chunks.Take(1500).GroupBy(c => c.DocumentId).Take(200))
                    {
                        vocabulary[group.Key] = group.Take(12)
                            .SelectMany(c => Word.Matches(c.Text[..Math.Min(c.Text.Length, 6000)]).Cast<Match>())
                            .Select(m => m.Value.ToLowerInvariant()).Where(w => !Stop.Contains(w))
                            .GroupBy(w => w).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                            .Take(48).Select(g => g.Key).ToArray();
                    }
                    cache.Set("discovery-v1-doc-" + index.Revision, vocabulary, TimeSpan.FromMinutes(5));
                }
                documentStatus = "available";
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidOperationException) { }
        }
        return Ok(new { version = 1, datasets = compiler.DiscoveryCatalog(), values, valueStatus, documentVocabulary = vocabulary, documentStatus });
    }
}
