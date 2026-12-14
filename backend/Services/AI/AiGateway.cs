
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IrajeInsight.Api.DTOs;

namespace IrajeInsight.Api.Services.AI;

public sealed class AiGateway
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AiGateway> _logger;

    private sealed record Provider(
        string Name,
        string Model,
        string Endpoint,
        string? ApiKey
    );

    public AiGateway(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AiGateway> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    // Configured providers in fallback order
    private Provider[] GetProviders()
    {
        return
        [
            new Provider(
                "groq",
                _configuration["AI:Groq:Model"]
                    ?? "openai/gpt-oss-20b",
                "https://api.groq.com/openai/v1/chat/completions",
                _configuration["GROQ_API_KEY"]
            ),

            new Provider(
                "gemini",
                _configuration["AI:Gemini:Model"]
                    ?? "gemini-3.5-flash-lite",
                "https://generativelanguage.googleapis.com/v1beta/openai/chat/completions",
                _configuration["GEMINI_API_KEY"]
            ),

            new Provider(
                "openrouter",
                _configuration["AI:OpenRouter:Model"]
                    ?? "openrouter/free",
                "https://openrouter.ai/api/v1/chat/completions",
                _configuration["OPENROUTER_API_KEY"]
            )
        ];
    }

    // Configuration status without exposing API keys
    public IReadOnlyList<AiProviderInfo> GetProviderStatus()
    {
        return GetProviders()
            .Select(provider => new AiProviderInfo(
                provider.Name,
                provider.Model,
                !string.IsNullOrWhiteSpace(provider.ApiKey)
            ))
            .ToArray();
    }

    public async Task<AiResponse> CompleteJsonAsync(
        string systemPrompt,
        string userPrompt,
        string preferredProvider = "auto",
        Func<JsonElement, bool>? validator = null,
        CancellationToken cancellationToken = default)
    {
        var totalTimer = Stopwatch.StartNew();

        var attempts = new List<AiAttempt>();

        var providers = GetProviders();

        // A specific provider can be tested independently
        if (!preferredProvider.Equals(
                "auto",
                StringComparison.OrdinalIgnoreCase))
        {
            providers = providers
                .Where(provider =>
                    provider.Name.Equals(
                        preferredProvider,
                        StringComparison.OrdinalIgnoreCase
                    ))
                .ToArray();
        }

        foreach (var provider in providers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(provider.ApiKey))
            {
                attempts.Add(new AiAttempt(
                    provider.Name,
                    provider.Model,
                    "Skipped",
                    "API key is not configured.",
                    0,
                    null,
                    null
                ));

                continue;
            }

            var timer = Stopwatch.StartNew();

            long? inputTokens = null;
            long? outputTokens = null;

            string actualModel = provider.Model;

            try
            {
                using var timeout =
                    CancellationTokenSource
                        .CreateLinkedTokenSource(
                            cancellationToken
                        );

                timeout.CancelAfter(
                    TimeSpan.FromSeconds(20)
                );

                using var client =
                    _httpClientFactory.CreateClient(
                        "EnterpriseAI"
                    );

                using var request =
                    new HttpRequestMessage(
                        HttpMethod.Post,
                        provider.Endpoint
                    );

                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        provider.ApiKey
                    );

                var payload =
                    new Dictionary<string, object>
                    {
                        ["model"] = provider.Model,

                        ["messages"] = new[]
                        {
                            new
                            {
                                role = "system",
                                content = systemPrompt
                            },
                            new
                            {
                                role = "user",
                                content = userPrompt
                            }
                        },

                        ["stream"] = false,

                        ["max_tokens"] = 2048,

                        ["response_format"] = new
                        {
                            type = "json_object"
                        }
                    };

                if (provider.Name == "groq")
                {
                    payload["reasoning_effort"] = "low";
                }

                if (provider.Name == "gemini")
                {
                    payload["reasoning_effort"] = "low";
                }

                request.Content =
                    JsonContent.Create(payload);

                using var response =
                    await client.SendAsync(
                        request,
                        timeout.Token
                    );

                if (!response.IsSuccessStatusCode)
                {
                    int statusCode =
                        (int)response.StatusCode;

                    string error = statusCode switch
                    {
                        400 => "Invalid provider request.",
                        401 => "Invalid API key.",
                        402 => "Payment or credit required.",
                        403 => "Provider access denied.",
                        404 => "Model or endpoint unavailable.",
                        429 => "Rate limit or quota exceeded.",
                        >= 500 => "Provider server error.",
                        _ => "Provider request failed."
                    };

                    attempts.Add(new AiAttempt(
                        provider.Name,
                        provider.Model,
                        "Failed",
                        $"{statusCode}: {error}",
                        timer.ElapsedMilliseconds,
                        null,
                        null
                    ));

                    _logger.LogWarning(
                        "AI provider {Provider} returned HTTP {Code}",
                        provider.Name,
                        statusCode
                    );

                    continue;
                }

                string responseBody =
                    await response.Content
                        .ReadAsStringAsync(timeout.Token);

                using var responseDocument =
                    JsonDocument.Parse(responseBody);

                var root = responseDocument.RootElement;

                if (root.TryGetProperty(
                        "model", out var modelElement)
                    && modelElement.ValueKind ==
                        JsonValueKind.String)
                {
                    actualModel =
                        modelElement.GetString()
                        ?? provider.Model;
                }

                if (root.TryGetProperty(
                        "usage", out var usage)
                    && usage.ValueKind ==
                        JsonValueKind.Object)
                {
                    inputTokens =
                        ReadTokenCount(
                            usage,
                            "prompt_tokens"
                        );

                    outputTokens =
                        ReadTokenCount(
                            usage,
                            "completion_tokens"
                        );
                }

                var choices = root.GetProperty("choices");

                if (choices.ValueKind !=
                        JsonValueKind.Array
                    || choices.GetArrayLength() == 0)
                {
                    throw new JsonException(
                        "No AI completion was returned."
                    );
                }

                var choice = choices[0];

                if (choice.TryGetProperty(
                        "finish_reason", out var reason)
                    && reason.GetString() is
                        "length" or "content_filter")
                {
                    throw new JsonException(
                        "Incomplete AI response."
                    );
                }

                var message =
                    choice.GetProperty("message");

                string? content =
                    message.GetProperty("content")
                        .GetString();

                if (string.IsNullOrWhiteSpace(content))
                {
                    throw new JsonException(
                        "Empty AI response."
                    );
                }

                using var outputDocument =
                    JsonDocument.Parse(content);

                var output =
                    outputDocument.RootElement.Clone();

                if (output.ValueKind !=
                    JsonValueKind.Object)
                {
                    throw new JsonException(
                        "Expected a JSON object."
                    );
                }

                // Optional application-level validation
                if (validator is not null
                    && !validator(output))
                {
                    throw new JsonException(
                        "Response failed application validation."
                    );
                }

                attempts.Add(new AiAttempt(
                    provider.Name,
                    actualModel,
                    "Success",
                    null,
                    timer.ElapsedMilliseconds,
                    inputTokens,
                    outputTokens
                ));

                _logger.LogInformation(
                    "AI request completed using {Provider} in {Latency} ms",
                    provider.Name,
                    timer.ElapsedMilliseconds
                );

                return new AiResponse(
                    true,
                    provider.Name,
                    actualModel,
                    output,
                    inputTokens,
                    outputTokens,
                    totalTimer.ElapsedMilliseconds,
                    attempts.Count > 1,
                    null,
                    attempts.ToArray()
                );
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                attempts.Add(new AiAttempt(
                    provider.Name,
                    actualModel,
                    "Failed",
                    "Provider request timed out.",
                    timer.ElapsedMilliseconds,
                    inputTokens,
                    outputTokens
                ));
            }
            catch (HttpRequestException)
            {
                attempts.Add(new AiAttempt(
                    provider.Name,
                    actualModel,
                    "Failed",
                    "Network or provider connection error.",
                    timer.ElapsedMilliseconds,
                    inputTokens,
                    outputTokens
                ));
            }
            catch (Exception exception)
                when (
                    exception is JsonException
                    or InvalidOperationException
                    or KeyNotFoundException
                )
            {
                attempts.Add(new AiAttempt(
                    provider.Name,
                    actualModel,
                    "Failed",
                    "Invalid or unsupported AI response.",
                    timer.ElapsedMilliseconds,
                    inputTokens,
                    outputTokens
                ));

                _logger.LogWarning(
                    "Invalid response from AI provider {Provider}",
                    provider.Name
                );
            }
        }

        return new AiResponse(
            false,
            null,
            null,
            null,
            null,
            null,
            totalTimer.ElapsedMilliseconds,
            false,
            "No selected AI provider returned a valid response.",
            attempts.ToArray()
        );
    }

    private static long? ReadTokenCount(
        JsonElement element,
        string propertyName)
    {
        if (element.TryGetProperty(
                propertyName, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out long count))
        {
            return count;
        }

        return null;
    }
}
