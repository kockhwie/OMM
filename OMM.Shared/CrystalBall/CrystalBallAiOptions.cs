namespace OMM.Shared.CrystalBall;

/// <summary>
/// Configuration for Crystal Ball AI model routing, retries, and circuit breaker.
/// Bound from configuration section "CrystalBall:Ai".
/// </summary>
public sealed class CrystalBallAiOptions
{
    public bool Enabled { get; set; } = true;
    public string Provider { get; set; } = "Gemini";
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 30;
    /// <summary>Upper bound sent to the provider for each structured response.</summary>
    public int MaximumOutputTokensPerCall { get; set; } = 4_096;

    /// <summary>Per-purpose model routing and fallback chains keyed by <see cref="AiPurpose"/> name.</summary>
    public Dictionary<string, ModelRoutingOptions> ModelRouting { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public RetryOptions Retry { get; set; } = new();
    public CircuitBreakerOptions CircuitBreaker { get; set; } = new();

    /// <summary>Optional per-model pricing in USD per 1M input/output tokens for cost estimation.</summary>
    public Dictionary<string, ModelPricingOptions> PricingPerMillionTokens { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ModelRoutingOptions
{
    public string Primary { get; set; } = string.Empty;
    public List<string> Fallbacks { get; set; } = [];
    public int MaxAttemptsPerModel { get; set; } = 2;
    public int TotalTimeBudgetSeconds { get; set; } = 45;
}

public sealed class RetryOptions
{
    public int InitialDelaySeconds { get; set; } = 1;
    public int MaxDelaySeconds { get; set; } = 16;
    public bool UseJitter { get; set; } = true;
}

public sealed class CircuitBreakerOptions
{
    public int ProviderFailureThreshold { get; set; } = 5;
    public int SafetyRefusalThreshold { get; set; } = 5;
    public int SchemaFailureThreshold { get; set; } = 5;
    public int LatencyBreachThreshold { get; set; } = 5;
    public int FailureWindowSeconds { get; set; } = 60;
    public int OpenDurationSeconds { get; set; } = 120;
    public int LatencyThresholdMilliseconds { get; set; } = 10_000;
}

public sealed class ModelPricingOptions
{
    public decimal InputUsd { get; set; }
    public decimal OutputUsd { get; set; }
}

public sealed class CrystalBallObservabilityOptions
{
    public decimal FailureRateAlertPercent { get; set; } = 25m;
    public int MinimumProviderAttemptsForFailureRateAlert { get; set; } = 5;
    public decimal DailyEstimatedCostAlertUsd { get; set; } = 10m;
}
