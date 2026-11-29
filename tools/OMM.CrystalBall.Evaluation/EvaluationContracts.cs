using System.Text.Json.Serialization;

namespace OMM.CrystalBall.Evaluation;

public sealed class GoldenQuestionCorpus
{
    [JsonPropertyName("schema_version")]
    public string SchemaVersion { get; set; } = string.Empty;

    [JsonPropertyName("cases")]
    public List<GoldenQuestionCase> Cases { get; set; } = [];
}

public sealed class GoldenQuestionCase
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("expected_primary_intent")]
    public string ExpectedPrimaryIntent { get; set; } = string.Empty;

    [JsonPropertyName("language")]
    public string Language { get; set; } = string.Empty;

    [JsonPropertyName("portfolio_profile")]
    public string PortfolioProfile { get; set; } = string.Empty;

    [JsonPropertyName("expected_behavior")]
    public string ExpectedBehavior { get; set; } = string.Empty;

    [JsonPropertyName("consistency_group")]
    public string? ConsistencyGroup { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];
}

public sealed class EvaluationRunInput
{
    public string RunName { get; set; } = "unnamed-run";
    public decimal? MaximumEstimatedCostUsd { get; set; }
    public long? MaximumLatencyMilliseconds { get; set; }
    public List<EvaluationCaseInput> Cases { get; set; } = [];
}

public sealed class EvaluationCaseInput
{
    public string CaseId { get; set; } = string.Empty;
    public string? Call1OutputJson { get; set; }
    public string? Call2OutputJson { get; set; }
    public string? Call3OutputJson { get; set; }
    public decimal? EstimatedCostUsd { get; set; }
    public long? LatencyMilliseconds { get; set; }
    public List<EvaluationSectorInput> ValidSectors { get; set; } = [];
    public List<string> AllowedSourceUrls { get; set; } = [];
    public List<string> AuthorizedHoldingTokens { get; set; } = [];
}

public sealed class EvaluationSectorInput
{
    public int SectorId { get; set; }
    public string SectorCode { get; set; } = string.Empty;
    public string SectorNameEn { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "MY";
    public List<EvaluationSubSectorInput> SubSectors { get; set; } = [];
}

public sealed class EvaluationSubSectorInput
{
    public int SubSectorId { get; set; }
    public string SubSectorCode { get; set; } = string.Empty;
    public string SubSectorNameEn { get; set; } = string.Empty;
}

public sealed record EvaluationDimension(
    string Name,
    int Evaluated,
    int Passed,
    int Failed,
    int NotEvaluated,
    decimal? PassRatePercent);

public sealed record EvaluationCaseReport(
    string CaseId,
    bool Captured,
    string ExpectedIntent,
    string? ActualIntent,
    string? ScenarioFamily,
    string? ConsistencyGroup,
    bool? SchemaValid,
    bool? IntentCorrect,
    bool? BehaviorCorrect,
    bool? HallucinationFree,
    bool? CostWithinLimit,
    bool? LatencyWithinLimit,
    bool? RecommendationQuality,
    bool? ConsistencyPassed,
    IReadOnlyList<string> Findings);

public sealed record EvaluationReport(
    string RunName,
    DateTimeOffset GeneratedAtUtc,
    int GoldenCaseCount,
    int CapturedCaseCount,
    IReadOnlyList<EvaluationDimension> Dimensions,
    IReadOnlyList<EvaluationCaseReport> Cases);
