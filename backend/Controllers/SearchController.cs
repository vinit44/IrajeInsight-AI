using System.Diagnostics;
using System.Net;
using System.Text.Json;
using IrajeInsight.Api.Data;
using IrajeInsight.Api.Services.AI;
using IrajeInsight.Api.Services.Intelligence;
using IrajeInsight.Api.Services.Documents;
using Microsoft.AspNetCore.Mvc;
using MySqlConnector;

namespace IrajeInsight.Api.Controllers;

public sealed record SearchRequest(string? Question, string? Mode, string? PreviousQuestion = null);

[ApiController]
[Route("api/search")]
public sealed class SearchController(
    DatabaseConnection database,
    AiGateway ai,
    QueryCompiler compiler,
    DocumentSearch documents,
    ILogger<SearchController> logger) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Search([FromBody] SearchRequest request, CancellationToken cancellationToken)
    {
        // Local synthetic prototype only. Replace with authenticated authorization before deployment.
        var remote = HttpContext.Connection.RemoteIpAddress;
        if (remote is null || !IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote)) return NotFound();
        var question = request.Question?.Trim();
        var mode = request.Mode?.Trim().ToLowerInvariant() ?? "auto";
        if (string.IsNullOrWhiteSpace(question) || question.Length > 2000)
            return BadRequest(new { status = "invalid_request", message = "Enter a question of 1 to 2,000 characters." });
        if (mode is not ("auto" or "precision" or "documents" or "verified"))
            return BadRequest(new { status = "invalid_request", message = "Unknown intelligence mode." });
        string originalQuestion = question;
        var timer = Stopwatch.StartNew();
        try
        {
            question = QuestionInterpreter.Interpret(originalQuestion, request.PreviousQuestion, null);
            // Explicit Documents mode does not need a MySQL connection.
            if (mode == "documents" || (mode == "auto" && DocumentSearch.IsDocumentRequest(question)))
                return Ok(await documents.SearchAsync(question, cancellationToken));
            Snapshot snapshot;
            await using (var connection = database.CreateConnection())
            {
                await connection.OpenAsync(cancellationToken);
                const string metadataSql = "SELECT start_inclusive, snapshot_cutoff_exclusive, timezone_name, synthetic FROM dataset_metadata WHERE snapshot_id = 1";
                await using var command = new MySqlCommand(metadataSql, connection);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                    return StatusCode(503, new { status = "unavailable", message = "Dataset metadata is missing." });
                snapshot = new(reader.GetDateTime(0), reader.GetDateTime(1), reader.GetString(2), reader.GetBoolean(3));
            }
            if (!snapshot.Synthetic || snapshot.Timezone != "Asia/Kolkata" || snapshot.Start >= snapshot.Cutoff)
                return StatusCode(503, new { status = "unavailable", message = "This prototype only supports the configured synthetic IST snapshot." });

            question = QuestionInterpreter.Interpret(originalQuestion, request.PreviousQuestion, snapshot);
            if (mode == "auto" && DocumentSearch.IsDocumentRequest(question)) return Ok(await documents.SearchAsync(question, cancellationToken));
            if (mode == "verified" && DocumentSearch.IsDocumentRequest(question)) return Ok(new { status = "unsupported", message = "Verified mode checks structured query plans. Use Documents mode for document evidence.", interpretedQuestion = question });

            // Resolve well-defined headcount semantics before invoking a model.
            // Auto and Precision share this path; no AI call or quota is needed.
            PlanningDecision? decision = compiler.TryCompileHeadcount(question, snapshot) ?? compiler.TryCompileLoginCount(question, snapshot) ?? compiler.TryCompileAnalytics(question, snapshot);
            string planningMethod = decision is null ? "ai" : "business_rule";
            object? aiInfo = null;
            string verification = mode == "verified" ? "deterministic_rule" : "not_requested";
            async Task<(PlanningDecision? Plan, object Info, bool Valid)> PlanWith(string provider)
            {
                PlanningDecision? candidate = null;
                var response = await ai.CompleteJsonAsync(
                    compiler.BuildPrompt(snapshot), JsonSerializer.Serialize(new { question }),
                    preferredProvider: provider,
                    validator: output =>
                    {
                        try { candidate = compiler.Compile(output, snapshot); return true; }
                        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
                        { candidate = null; return false; }
                    }, cancellationToken: cancellationToken);
                object info = new { response.Provider, response.Model, response.InputTokens, response.OutputTokens, response.LatencyMs, response.FallbackUsed, response.Attempts };
                bool valid = response.Success && candidate is not null && (provider == "auto" || string.Equals(response.Provider, provider, StringComparison.OrdinalIgnoreCase));
                return (candidate, info, valid);
            }
            if (decision is null && mode == "verified")
            {
                // Independent planning, same validated snapshot. Do not execute either plan if they disagree.
                var plans = await Task.WhenAll(PlanWith("groq"), PlanWith("gemini"));
                aiInfo = new { groq = plans[0].Info, gemini = plans[1].Info };
                planningMethod = "dual_model";
                if (!plans.All(p => p.Valid)) return Ok(new { status = "verification_unavailable", message = "Both independent providers must produce a valid plan. No query was executed.", planningMethod, verification = "unavailable", interpretedQuestion = question, ai = aiInfo, totalLatencyMs = timer.ElapsedMilliseconds });
                var first = plans[0].Plan!; var second = plans[1].Plan!;
                if (first.Intent != second.Intent || JsonSerializer.Serialize(first.Query) != JsonSerializer.Serialize(second.Query))
                    return Ok(new { status = "verification_disagreement", message = "The two models produced different validated query plans. No query was executed. Refine the question or use Precision mode with SQL evidence.", planningMethod, verification = "disagreement", interpretedQuestion = question, ai = aiInfo, totalLatencyMs = timer.ElapsedMilliseconds });
                decision = first;
                verification = first.Query is null ? "intent_agreement" : "plan_agreement";
            }
            else if (decision is null)
            {
                var planned = await PlanWith("auto");
                decision = planned.Plan; aiInfo = planned.Info;
                if (!planned.Valid || decision is null)
                    return StatusCode(503, new { status = "ai_unavailable", message = "No AI provider produced a valid query plan. Try again or rephrase your question.", planningMethod, interpretedQuestion = question, ai = aiInfo });
            }
            if (decision.Intent == "document" && mode == "auto") return Ok(await documents.SearchAsync(question, cancellationToken));
            if (decision.Intent == "document" && mode == "verified") return Ok(new { status = "unsupported", message = "Use Documents mode to retrieve and inspect document evidence.", planningMethod, verification, interpretedQuestion = question, ai = aiInfo });
            if (decision.Query is not { } query)
                return Ok(new { status = decision.Intent, message = decision.Message, planningMethod, verification, interpretedQuestion = question, ai = aiInfo, snapshotCutoff = snapshot.Cutoff, timezone = snapshot.Timezone });
            var coverage = new { query.RequestedStart, query.RequestedEnd, query.EffectiveStart, query.EffectiveEnd, query.PartialCoverage, query.NoCoverage };
            if (query.NoCoverage)
                return Ok(new { status = "no_coverage", message = "The requested time range is outside the available dataset. This does not mean that zero events occurred.", coverage, snapshotStart = snapshot.Start, snapshotCutoff = snapshot.Cutoff, timezone = snapshot.Timezone, planningMethod, verification, interpretedQuestion = question, ai = aiInfo });

            var rows = new List<object?[]>();
            await using (var connection = database.CreateConnection())
            {
                await connection.OpenAsync(cancellationToken);
                await using var command = new MySqlCommand(query.Sql, connection) { CommandTimeout = 15 };
                foreach (var parameter in query.Parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var row = new object?[reader.FieldCount];
                    for (int i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    rows.Add(row);
                }
            }
            bool hasMore = rows.Count > query.Limit;
            if (hasMore) rows.RemoveAt(rows.Count - 1);
            bool truncated = hasMore && !query.IntentionalLimit;
            // Deterministic answer from SQL; never ask the model to invent a narrative or numbers.
            string message = rows.Count == 0 ? "No matching records in the available data." :
                rows.Count == 1 && query.Columns.Count == 1 ? $"{query.Columns[0].Label}: {Format(rows[0][0], query.Columns[0].Type)}" :
                $"Returned {rows.Count} result row(s). See the table and query details.";
            if (planningMethod == "business_rule" && rows.Count == 1 && query.Columns.Count == 1 && rows[0][0] is not null && (query.Columns[0].Label.StartsWith("Login ", StringComparison.Ordinal) || query.Columns[0].Label.EndsWith(" employees", StringComparison.Ordinal)))
            {
                var count = Convert.ToInt64(rows[0][0], System.Globalization.CultureInfo.InvariantCulture)
                    .ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                string label = query.Columns[0].Label;
                message = label.StartsWith("Login ", StringComparison.Ordinal) ? $"{label}: {count}." : label == "Total employees"
                    ? $"Total number of employees in the organization: {count}."
                    : $"Number of {label.ToLowerInvariant()} in the organization: {count}.";
            }
            return Ok(new
            {
                status = "success", message, mode, planningMethod, verification, interpretedQuestion = question, columns = query.Columns, rows,
                rowCount = rows.Count, truncated, hasMore, intentionalLimit = query.IntentionalLimit, resultLimit = query.Limit,
                sources = query.Sources, sqlTemplate = query.Sql, parameters = query.Parameters,
                coverage, snapshotStart = snapshot.Start, snapshotCutoff = snapshot.Cutoff,
                timezone = snapshot.Timezone, synthetic = true, ai = aiInfo, totalLatencyMs = timer.ElapsedMilliseconds
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is MySqlException or InvalidOperationException or TimeoutException or OperationCanceledException or IOException or JsonException)
        {
            logger.LogWarning("Analytics request failed: {ErrorType}", ex.GetType().Name);
            return StatusCode(503, new { status = "unavailable", message = "The enterprise query could not be completed. Verify the database or document index. No answer was guessed." });
        }
    }
    private static string Format(object? value, string type)
    {
        if (value is null) return "Not available";
        var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        return type == "percent" ? text + "%" : text;
    }
}
