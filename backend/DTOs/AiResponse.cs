
using System.Text.Json;

namespace IrajeInsight.Api.DTOs;

public sealed record AiProviderInfo(
    string Provider,
    string Model,
    bool Configured
);

public sealed record AiAttempt(
    string Provider,
    string Model,
    string Status,
    string? Error,
    long LatencyMs,
    long? InputTokens,
    long? OutputTokens
);

public sealed record AiResponse(
    bool Success,
    string? Provider,
    string? Model,
    JsonElement? Output,
    long? InputTokens,
    long? OutputTokens,
    long LatencyMs,
    bool FallbackUsed,
    string? Error,
    IReadOnlyList<AiAttempt> Attempts
);
