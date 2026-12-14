
using System.Net;
using Microsoft.AspNetCore.Mvc;
using IrajeInsight.Api.Services.AI;

namespace IrajeInsight.Api.Controllers;

[ApiController]
[Route("api/ai")]
public sealed class AiController : ControllerBase
{
    private readonly AiGateway _aiGateway;
    private readonly IConfiguration _configuration;

    public AiController(
        AiGateway aiGateway,
        IConfiguration configuration)
    {
        _aiGateway = aiGateway;
        _configuration = configuration;
    }

    private bool DiagnosticsAllowed()
    {
        var remoteAddress =
            HttpContext.Connection.RemoteIpAddress;

        return _configuration.GetValue<bool>(
                   "AI:EnableDiagnostics"
               )
               && remoteAddress is not null
               && IPAddress.IsLoopback(remoteAddress);
    }

    // Check which providers have API keys configured
    [HttpGet("status")]
    public IActionResult GetStatus()
    {
        if (!DiagnosticsAllowed())
        {
            return NotFound();
        }

        var providers =
            _aiGateway.GetProviderStatus();

        return Ok(new
        {
            configuredProviders =
                providers.Count(p => p.Configured),

            totalProviders = providers.Count,

            fallbackOrder = new[]
            {
                "groq",
                "gemini",
                "openrouter"
            },

            providers
        });
    }

    // Perform a real provider connectivity test
    [HttpPost("test")]
    public async Task<IActionResult> TestProvider(
        [FromQuery] string provider = "auto",
        CancellationToken cancellationToken = default)
    {
        if (!DiagnosticsAllowed())
        {
            return NotFound();
        }

        provider = provider.Trim().ToLowerInvariant();

        if (provider is not
            ("auto" or "groq" or "gemini" or "openrouter"))
        {
            return BadRequest(new
            {
                message = "Unknown AI provider."
            });
        }

        const string systemPrompt = """
            You are an API connectivity test assistant.
            Respond only with valid JSON.
            Do not include markdown or extra text.
            """;

        const string userPrompt = """
            Return a JSON object containing exactly
            one field named status with the value ok.
            """;

        var response =
            await _aiGateway.CompleteJsonAsync(
                systemPrompt,
                userPrompt,
                provider,

                validator: output =>
                    output.EnumerateObject().Count() == 1
                    && output.TryGetProperty(
                        "status", out var status
                    )
                    && status.ValueKind ==
                        System.Text.Json.JsonValueKind.String
                    && status.GetString() == "ok",

                cancellationToken: cancellationToken
            );

        if (!response.Success)
        {
            return StatusCode(503, response);
        }

        return Ok(response);
    }
}
