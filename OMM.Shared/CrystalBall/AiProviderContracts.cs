namespace OMM.Shared.CrystalBall;

/// <summary>
/// Identifies which stage of the 3-call Crystal Ball pipeline is invoking the AI provider.
/// </summary>
public enum AiPurpose
{
    QuestionUnderstanding = 1,
    ScenarioAnalysis = 2,
    PortfolioPlaybook = 3
}

/// <summary>
/// Provider-agnostic request for structured JSON completion in Crystal Ball.
/// <see cref="MaximumAttempts"/> is a total cap across all configured models.
/// </summary>
public sealed record AiCompletionRequest(
    string CorrelationId,
    AiPurpose Purpose,
    string SystemInstruction,
    string UserContent,
    object? ResponseSchema = null,
    string PromptVersion = "v1",
    string SchemaVersion = "v1",
    string? ModelOverride = null,
    int MaximumAttempts = 4,
    double? Temperature = null);

/// <summary>
/// Provider-agnostic result containing raw JSON output, telemetry, and retry classification.
/// </summary>
public sealed record AiCompletionResult(
    bool Succeeded,
    string? ContentJson,
    string? ModelUsed,
    int Attempts,
    int InputTokens,
    int OutputTokens,
    long LatencyMs,
    decimal EstimatedCostUsd,
    bool IsRetryable,
    bool IsSafetyRefusal,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    bool IsCacheHit = false)
{
    public static AiCompletionResult FromCache(string contentJson) => new(
        Succeeded: true,
        ContentJson: contentJson,
        ModelUsed: "cache",
        Attempts: 0,
        InputTokens: 0,
        OutputTokens: 0,
        LatencyMs: 0,
        EstimatedCostUsd: 0m,
        IsRetryable: false,
        IsSafetyRefusal: false,
        IsCacheHit: true);
}

/// <summary>
/// Abstraction over LLM providers used by Crystal Ball.
/// Application code must depend only on this interface and never on provider-specific SDKs or model names.
/// </summary>
public interface IAiProvider
{
    string ProviderName { get; }

    Task<AiCompletionResult> CompleteJsonAsync(
        AiCompletionRequest request,
        CancellationToken cancellationToken = default);
}
