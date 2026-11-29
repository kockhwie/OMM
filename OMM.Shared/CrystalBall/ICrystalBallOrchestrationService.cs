namespace OMM.Shared.CrystalBall;

public sealed record OrchestratorRequest(
    string QuestionText,
    string IdempotencyKey,
    bool PortfolioAnalysisOptIn = false,
    bool MemberAiProcessingConsent = false,
    string Language = "en",
    Guid? ParentAnalysisId = null);

public sealed record OrchestratorResult(
    bool Succeeded,
    CrystalBallAnalysis? Analysis,
    string? UserMessage,
    IReadOnlyList<string> ClarifyingQuestions,
    bool IsIdempotentReplay = false,
    bool IsFeatureDisabled = false)
{
    public CrystalBallJobStatus Status => Analysis?.Status ?? CrystalBallJobStatus.FAILED_VALIDATION;
}

public sealed record OrchestratorProgressUpdate(Guid AnalysisId, CrystalBallJobStatus Status, string? StageKey = null);

public interface ICrystalBallOrchestrationService
{
    Task<OrchestratorResult> RunAnalysisAsync(
        OrchestratorRequest request,
        IProgress<OrchestratorProgressUpdate>? progress = null,
        CancellationToken ct = default);

    Task<OrchestratorResult> SubmitClarificationAsync(
        Guid parentAnalysisId,
        string clarificationText,
        IProgress<OrchestratorProgressUpdate>? progress = null,
        CancellationToken ct = default);
}

public sealed class CrystalBallQuotaOptions
{
    public int DailyLimit { get; set; } = 1;
    public int MonthlyLimit { get; set; } = 10;
    public int MaxConcurrentAnalysesPerMember { get; set; } = 1;
    public int MaxTokensPerAnalysis { get; set; } = 12_000;
    /// <summary>Set to zero to disable; a positive cap requires model pricing and a per-analysis reservation.</summary>
    public decimal DailyProviderSpendCapUsd { get; set; }
    /// <summary>Maximum USD reserved for one analysis while it is active.</summary>
    public decimal MaxSpendPerAnalysisUsd { get; set; }
    public int MaxMentionedStockTerms { get; set; } = 20;
    public int MaxStockMatches { get; set; } = 30;
    public int MaxHistoricalEventReferences { get; set; } = 10;
    public int MaxPortfolioHoldings { get; set; } = 100;

    /// <summary>Operator-maintained UTC reset times keyed by public member ID.</summary>
    public Dictionary<string, DateTimeOffset> AdminQuotaResetAtUtcByMemberId { get; set; } = new(StringComparer.Ordinal);
}