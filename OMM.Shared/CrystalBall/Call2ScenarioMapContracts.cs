using System.Text.Json.Serialization;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Strict strongly-typed output of AI Call 2 (Scenario Map).
/// </summary>
public sealed record Call2Output(
    [property: JsonPropertyName("scenario")] Call2Scenario Scenario,
    [property: JsonPropertyName("transmission_graph")] Call2TransmissionGraph TransmissionGraph,
    [property: JsonPropertyName("sector_impacts")] IReadOnlyList<Call2SectorImpact> SectorImpacts,
    [property: JsonPropertyName("unverified_claim_paths")] Call2UnverifiedClaimPaths? UnverifiedClaimPaths,
    [property: JsonPropertyName("sources")] IReadOnlyList<Call2SourceItem> Sources);

public sealed record Call2Scenario(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("scenario_family")] string ScenarioFamily,
    [property: JsonPropertyName("scenario_label")] string ScenarioLabel,
    [property: JsonPropertyName("scenario_type")] string? ScenarioType,
    [property: JsonPropertyName("scenario_type_confidence")] decimal? ScenarioTypeConfidence,
    [property: JsonPropertyName("scenario_type_source")] string ScenarioTypeSource,
    [property: JsonPropertyName("base_case")] string BaseCase,
    [property: JsonPropertyName("upside_case")] string? UpsideCase,
    [property: JsonPropertyName("downside_case")] string? DownsideCase,
    [property: JsonPropertyName("time_horizon")] string TimeHorizon,
    [property: JsonPropertyName("overall_market_impact")] string OverallMarketImpact,
    [property: JsonPropertyName("analysis_confidence")] string AnalysisConfidence);

public sealed record Call2TransmissionGraph(
    [property: JsonPropertyName("nodes")] IReadOnlyList<Call2GraphNode> Nodes,
    [property: JsonPropertyName("edges")] IReadOnlyList<Call2GraphEdge> Edges);

public sealed record Call2GraphNode(
    [property: JsonPropertyName("node_id")] string NodeId,
    [property: JsonPropertyName("node_type")] string NodeType,
    [property: JsonPropertyName("omm_sector_id")] int? OmmSectorId,
    [property: JsonPropertyName("omm_subsector_id")] int? OmmSubsectorId,
    [property: JsonPropertyName("omm_subsector_code")] string? OmmSubsectorCode,
    [property: JsonPropertyName("label")] string Label);

public sealed record Call2GraphEdge(
    [property: JsonPropertyName("from_node_id")] string FromNodeId,
    [property: JsonPropertyName("to_node_id")] string ToNodeId,
    [property: JsonPropertyName("relationship")] string Relationship,
    [property: JsonPropertyName("impact_direction")] string ImpactDirection,
    [property: JsonPropertyName("impact_strength")] string ImpactStrength,
    [property: JsonPropertyName("rationale")] string Rationale);

public sealed record Call2SectorImpact(
    [property: JsonPropertyName("omm_sector_id")] int OmmSectorId,
    [property: JsonPropertyName("sector_name")] string SectorName,
    [property: JsonPropertyName("omm_subsector_id")] int? OmmSubsectorId,
    [property: JsonPropertyName("omm_subsector_code")] string? OmmSubsectorCode,
    [property: JsonPropertyName("omm_subsector_name")] string? OmmSubsectorName,
    [property: JsonPropertyName("impact_direction")] string ImpactDirection,
    [property: JsonPropertyName("impact_strength")] string ImpactStrength,
    [property: JsonPropertyName("opportunity_or_risk")] string OpportunityOrRisk,
    [property: JsonPropertyName("time_horizon")] string TimeHorizon,
    [property: JsonPropertyName("rationale")] string Rationale,
    [property: JsonPropertyName("monitoring_triggers")] IReadOnlyList<string> MonitoringTriggers);

public sealed record Call2UnverifiedClaimPaths(
    [property: JsonPropertyName("if_claim_is_true")] Call2ClaimPathBranch IfClaimIsTrue,
    [property: JsonPropertyName("if_claim_is_false_but_believed")] Call2ClaimPathBranch IfClaimIsFalseButBelieved);

public sealed record Call2ClaimPathBranch(
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("sector_impacts")] IReadOnlyList<Call2SectorImpact> SectorImpacts);

public sealed record Call2SourceItem(
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("publisher")] string? Publisher,
    [property: JsonPropertyName("url")] string? Url);

public sealed record ScenarioAnalysisResult(
    bool Succeeded,
    Call2Output? Output,
    AiCompletionResult AiResult,
    IReadOnlyList<string> ValidationErrors);

public interface IScenarioAnalysisService
{
    Task<ScenarioAnalysisResult> AnalyseScenarioAsync(
        string userQuestion,
        Call1Output call1,
        CrystalBallRetrievalResult retrieval,
        string correlationId,
        bool capturePromptTrace = false,
        CancellationToken cancellationToken = default);
}
