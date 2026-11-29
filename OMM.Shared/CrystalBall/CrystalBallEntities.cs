using OMM.Shared.Models.MasterData;

namespace OMM.Shared.CrystalBall;

public sealed class CrystalBallStockSectorMapping
{
    public Guid MappingId { get; set; }
    public int StockId { get; set; }
    public string ScenarioTheme { get; set; } = string.Empty;
    public int SectorId { get; set; }
    public int? SubSectorId { get; set; }
    public decimal RelevanceScore { get; set; }
    public bool IsActive { get; set; } = true;
    public string? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? ModifiedByUserId { get; set; }
    public DateTimeOffset? ModifiedAt { get; set; }
    public string? DeletedByUserId { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
    public bool IsDeleted { get; set; }

    public Stock Stock { get; set; } = null!;
    public Sector Sector { get; set; } = null!;
    public SubSector? SubSector { get; set; }
}

public sealed class CrystalBallAnalysis
{
    public Guid AnalysisId { get; set; }
    public string MemberId { get; set; } = string.Empty;
    public string QuestionText { get; set; } = string.Empty;
    public string? NormalizedQuestion { get; set; }
    public string? NormalizedScenarioKey { get; set; }
    public string PrimaryIntent { get; set; } = "UNKNOWN";
    public string SecondaryIntentsJson { get; set; } = "[]";
    public string ClaimStatus { get; set; } = "NOT_CHECKED";
    public string TimeFramingJson { get; set; } = "{}";
    public string AnalysisBadgesJson { get; set; } = "[]";
    public string FinancialRelevance { get; set; } = "UNKNOWN";
    public CrystalBallJobStatus Status { get; set; } = CrystalBallJobStatus.QUEUED;
    public string StageStatesJson { get; set; } = "{}";
    public string Language { get; set; } = "en";
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? ParentAnalysisId { get; set; }
    public bool PortfolioAnalysisOptIn { get; set; }
    public bool MemberAiProcessingConsent { get; set; }
    public string? SectorTaxonomyVersion { get; set; }
    public Guid? PortfolioSnapshotId { get; set; }
    public string? PortfolioSnapshotVersion { get; set; }
    public DateTimeOffset? PortfolioSnapshotCapturedAt { get; set; }
    public string? DenominatorBasis { get; set; }
    public string PromptVersion { get; set; } = "v1";
    public string SchemaVersion { get; set; } = "v1";
    public string? ModelUsed { get; set; }
    public string? ProviderUsed { get; set; }
    public bool FallbackUsed { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCost { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }

    public ICollection<CrystalBallScenario> Scenarios { get; set; } = [];
    public ICollection<CrystalBallSource> Sources { get; set; } = [];
    public ICollection<CrystalBallAiAttempt> AiAttempts { get; set; } = [];
    public ICollection<CrystalBallHistoricalEventReference> HistoricalEventReferences { get; set; } = [];
    public ICollection<CrystalBallFeedback> Feedback { get; set; } = [];
}

public sealed class CrystalBallScenario
{
    public Guid ScenarioId { get; set; }
    public Guid AnalysisId { get; set; }
    public string ScenarioTitle { get; set; } = string.Empty;
    public string? ScenarioFamily { get; set; }
    public string? ScenarioVariant { get; set; }
    public string? ScenarioLabel { get; set; }
    public string? ScenarioType { get; set; }
    public decimal? ScenarioTypeConfidence { get; set; }
    public string? ScenarioTypeSource { get; set; }
    public string SectorTaxonomyVersion { get; set; } = "v1";
    public string BaseCase { get; set; } = string.Empty;
    public string? UpsideCase { get; set; }
    public string? DownsideCase { get; set; }
    public string UnverifiedClaimPathsJson { get; set; } = "{}";
    public string MonitoringPlanJson { get; set; } = "[]";
    public string? Disclaimer { get; set; }
    public string TimeHorizon { get; set; } = "MEDIUM_TERM";
    public string OverallMarketImpact { get; set; } = "MIXED";
    public string AnalysisConfidence { get; set; } = "MEDIUM";
    public DateTimeOffset CreatedAt { get; set; }

    public CrystalBallAnalysis Analysis { get; set; } = null!;
    public ICollection<CrystalBallScenarioNode> Nodes { get; set; } = [];
    public ICollection<CrystalBallScenarioEdge> Edges { get; set; } = [];
    public ICollection<CrystalBallSectorImpact> SectorImpacts { get; set; } = [];
    public ICollection<CrystalBallPortfolioImpact> PortfolioImpacts { get; set; } = [];
    public ICollection<CrystalBallRecommendation> Recommendations { get; set; } = [];
}

public sealed class CrystalBallScenarioNode
{
    public Guid NodeId { get; set; }
    public Guid ScenarioId { get; set; }
    public string NodeType { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int? OmmSectorId { get; set; }
    public int? OmmSubsectorId { get; set; }
    public string? Ticker { get; set; }
    public string? CommodityCode { get; set; }
    public string? CountryCode { get; set; }
    public string? CurrencyCode { get; set; }

    public CrystalBallScenario Scenario { get; set; } = null!;
}

public sealed class CrystalBallScenarioEdge
{
    public Guid EdgeId { get; set; }
    public Guid ScenarioId { get; set; }
    public Guid FromNodeId { get; set; }
    public Guid ToNodeId { get; set; }
    public string Relationship { get; set; } = string.Empty;
    public string ImpactDirection { get; set; } = string.Empty;
    public string ImpactStrength { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;

    public CrystalBallScenario Scenario { get; set; } = null!;
}

public sealed class CrystalBallSectorImpact
{
    public Guid ImpactId { get; set; }
    public Guid ScenarioId { get; set; }
    public int OmmSectorId { get; set; }
    public string? SectorNameEn { get; set; }
    public int? OmmSubsectorId { get; set; }
    public string? SubsectorCode { get; set; }
    public string ImpactDirection { get; set; } = string.Empty;
    public string ImpactStrength { get; set; } = string.Empty;
    public string OpportunityOrRisk { get; set; } = string.Empty;
    public string TimeHorizon { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
    public string Confidence { get; set; } = string.Empty;
    public string MonitoringTriggersJson { get; set; } = "[]";

    public CrystalBallScenario Scenario { get; set; } = null!;
}

public sealed class CrystalBallPortfolioImpact
{
    public Guid ImpactId { get; set; }
    public Guid ScenarioId { get; set; }
    public Guid? HoldingId { get; set; }
    public string AssetIdentifierType { get; set; } = string.Empty;
    public string? AssetIdentifier { get; set; }
    public string? HoldingName { get; set; }
    public string AssetType { get; set; } = string.Empty;
    public int? OmmSectorId { get; set; }
    public string? SectorNameEn { get; set; }
    public int? OmmSubsectorId { get; set; }
    public string? SubsectorCode { get; set; }
    public decimal? PortfolioWeight { get; set; }
    public string? ScenarioSensitivity { get; set; }
    public decimal? ExposurePriorityScore { get; set; }
    public string ImpactDirection { get; set; } = string.Empty;
    public string OpportunityOrRisk { get; set; } = string.Empty;
    public string? Rationale { get; set; }
    public string MonitoringTriggersJson { get; set; } = "[]";
    public string DataCompleteness { get; set; } = string.Empty;

    public CrystalBallScenario Scenario { get; set; } = null!;
}

public sealed class CrystalBallRecommendation
{
    public Guid RecommendationId { get; set; }
    public Guid ScenarioId { get; set; }
    public string RecommendationAction { get; set; } = string.Empty;
    public string Confidence { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
    public string SuggestedAction { get; set; } = string.Empty;
    public string ConditionsJson { get; set; } = "[]";
    public string SuitabilityStatus { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public CrystalBallScenario Scenario { get; set; } = null!;
}

public sealed class CrystalBallSource
{
    public Guid SourceId { get; set; }
    public Guid AnalysisId { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? Publisher { get; set; }
    public string? Url { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset RetrievedAt { get; set; }
    public string? Reliability { get; set; }
    public string? UsedFor { get; set; }

    public CrystalBallAnalysis Analysis { get; set; } = null!;
}

public sealed class CrystalBallAiIncident
{
    public Guid IncidentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? Model { get; set; }
    public string Severity { get; set; } = "MEDIUM";
    public string Summary { get; set; } = string.Empty;
    public DateTimeOffset OpenedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? CreatedByUserId { get; set; }
    public string? ResolvedByUserId { get; set; }
    public string? ResolutionNotes { get; set; }
}

public sealed class CrystalBallFeedback
{
    public Guid FeedbackId { get; set; }
    public Guid AnalysisId { get; set; }
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public CrystalBallAnalysis Analysis { get; set; } = null!;
}

public sealed class CrystalBallAiAttempt
{
    public Guid AttemptId { get; set; }
    public Guid AnalysisId { get; set; }
    public string AiPurpose { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public int? LatencyMs { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCost { get; set; }
    public string PromptVersion { get; set; } = string.Empty;
    public string SchemaVersion { get; set; } = string.Empty;
    public bool Retryable { get; set; }
    public bool FallbackUsed { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public CrystalBallAnalysis Analysis { get; set; } = null!;
}

public sealed class CrystalBallHistoricalEvent
{
    public Guid HistoricalEventId { get; set; }
    public string ReferenceKey { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public DateOnly? EventStartDate { get; set; }
    public DateOnly? EventEndDate { get; set; }
    public string? EventType { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class CrystalBallHistoricalEventReference
{
    public Guid ReferenceId { get; set; }
    public Guid AnalysisId { get; set; }
    public Guid? HistoricalEventId { get; set; }
    public string ReferenceKey { get; set; } = string.Empty;
    public string EventName { get; set; } = string.Empty;
    public string? EventType { get; set; }
    public string? Description { get; set; }
    public bool IsVerified { get; set; }

    public CrystalBallAnalysis Analysis { get; set; } = null!;
}
