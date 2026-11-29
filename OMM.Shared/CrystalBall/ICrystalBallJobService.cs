namespace OMM.Shared.CrystalBall;

public sealed record CreateCrystalBallJobRequest(
    string MemberId,
    string QuestionText,
    string IdempotencyKey,
    string Language = "en",
    bool PortfolioAnalysisOptIn = false,
    bool MemberAiProcessingConsent = false,
    Guid? ParentAnalysisId = null,
    string PromptVersion = "v1",
    string SchemaVersion = "v1");

public sealed record CreateCrystalBallJobResult(
    CrystalBallAnalysis Analysis,
    bool WasExistingIdempotentHit);

/// <summary>
/// Manages Crystal Ball analysis job creation, idempotency, state transitions, and member-scoped retrieval.
/// </summary>
public interface ICrystalBallJobService
{
    Task<CreateCrystalBallJobResult> CreateOrGetExistingAsync(
        CreateCrystalBallJobRequest request,
        CancellationToken cancellationToken = default);

    Task<CrystalBallAnalysis?> GetByIdAsync(
        Guid analysisId,
        string memberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CrystalBallAnalysis>> GetHistoryAsync(
        string memberId,
        int take = 20,
        CancellationToken cancellationToken = default);

    Task<bool> TransitionStatusAsync(
        Guid analysisId,
        string memberId,
        CrystalBallJobStatus newStatus,
        string? stageKey = null,
        CrystalBallStageState? stageState = null,
        CancellationToken cancellationToken = default);

    Task<bool> CancelAsync(
        Guid analysisId,
        string memberId,
        CancellationToken cancellationToken = default);
}
