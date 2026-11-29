using System.Text.Json;
using System.Text.Json.Serialization;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Strict strongly-typed output of AI Call 3 (Portfolio &amp; Playbook).
/// Must never contain portfolio_weight, exposure_priority_score, or raw holding/member IDs.
/// </summary>
public sealed record Call3Output(
    [property: JsonPropertyName("portfolio_impacts")] IReadOnlyList<Call3PortfolioImpact> PortfolioImpacts,
    [property: JsonPropertyName("professional_view")] Call3ProfessionalView ProfessionalView,
    [property: JsonPropertyName("monitoring_plan")] IReadOnlyList<string> MonitoringPlan,
    [property: JsonPropertyName("disclaimer")] string Disclaimer);

public sealed record Call3PortfolioImpact(
    [property: JsonPropertyName("holding_token")] string HoldingToken,
    [property: JsonPropertyName("impact_direction")] string ImpactDirection,
    [property: JsonPropertyName("scenario_sensitivity")] string ScenarioSensitivity,
    [property: JsonPropertyName("opportunity_or_risk")] string OpportunityOrRisk,
    [property: JsonPropertyName("rationale")] string Rationale,
    [property: JsonPropertyName("monitoring_triggers")] IReadOnlyList<string> MonitoringTriggers);

public sealed record Call3ProfessionalView(
    [property: JsonPropertyName("recommendation_status")] string RecommendationStatus,
    [property: JsonPropertyName("primary_recommendation")] string PrimaryRecommendation,
    [property: JsonPropertyName("confidence")] string Confidence,
    [property: JsonPropertyName("rationale")] string Rationale,
    [property: JsonPropertyName("suggested_action")] string SuggestedAction,
    [property: JsonPropertyName("conditions")] IReadOnlyList<Call3Condition> Conditions,
    [property: JsonPropertyName("condition_summary")] IReadOnlyList<string> ConditionSummary);

public sealed record Call3Condition(
    [property: JsonPropertyName("condition_type")] string ConditionType,
    [property: JsonPropertyName("sector")] string? Sector,
    [property: JsonPropertyName("threshold")] decimal? Threshold,
    [property: JsonPropertyName("current_value")] JsonElement? CurrentValue,
    [property: JsonPropertyName("met")] bool Met);

/// <summary>
/// OMM-calculated holding exposure record combining validated AI sensitivity with deterministic backend weights.
/// </summary>
public sealed record CalculatedHoldingExposure(
    MinimisedHoldingContext Holding,
    Call3PortfolioImpact AiImpact,
    decimal PortfolioWeightPct,
    decimal SensitivityMultiplier,
    decimal ExposurePriorityScore);

public sealed record PortfolioPlaybookResult(
    bool Succeeded,
    Call3Output? Output,
    IReadOnlyList<CalculatedHoldingExposure> CalculatedExposures,
    AiCompletionResult AiResult,
    IReadOnlyList<string> ValidationErrors);

public interface IPortfolioPlaybookService
{
    Task<PortfolioPlaybookResult> AnalysePortfolioAsync(
        Call2Output call2,
        CrystalBallPortfolioSnapshot portfolioSnapshot,
        string correlationId,
        string? memberRiskProfile = null,
        string? memberId = null,
        bool capturePromptTrace = false,
        CancellationToken cancellationToken = default);
}
