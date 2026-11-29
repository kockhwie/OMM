namespace OMM.Shared.CrystalBall;

public sealed record CrystalBallRetrievalRequest(
    string MemberId,
    Call1Output Call1,
    bool PortfolioOptIn,
    bool MemberAiProcessingConsent,
    string SectorTaxonomyVersion = "v2.6");

public sealed record SubSectorTaxonomyItem(
    int SubSectorId,
    string SubSectorCode,
    string SubSectorNameEn);

public sealed record SectorTaxonomyItem(
    int SectorId,
    string SectorCode,
    string SectorNameEn,
    string CountryCode,
    IReadOnlyList<SubSectorTaxonomyItem> SubSectors);

public sealed record StockMappingItem(
    int StockId,
    string StockCode,
    string ShortNameEn,
    string MarketCode,
    string CountryCode,
    string Currency,
    int? SectorId,
    int? SubSectorId,
    string? SubSectorCode,
    IReadOnlyList<CompanyExposureMappingItem>? ExposureMappings = null);

public sealed record CompanyExposureMappingItem(
    string ScenarioTheme,
    int SectorId,
    int? SubSectorId,
    string? SubSectorCode,
    decimal RelevanceScore);

public sealed record HistoricalEventMatch(
    Guid? HistoricalEventId,
    string ReferenceKey,
    string EventName,
    string? EventType,
    string? Description,
    bool IsVerified);

/// <summary>
/// Holding record where <see cref="HoldingToken"/>, <see cref="WeightBand"/>, and sector metadata
/// may be sent to AI, while <see cref="RealMineId"/>, <see cref="RealPositionId"/>,
/// <see cref="ExactValue"/>, and <see cref="ExactWeightPct"/> stay strictly on the OMM backend.
/// </summary>
public sealed record MinimisedHoldingContext(
    string HoldingToken,
    AssetIdentifierType AssetIdentifierType,
    string AssetType,
    string DisplayLabel,
    string? TickerOrCode,
    string? MarketCode,
    string Currency,
    string WeightBand,
    int? OmmSectorId,
    int? OmmSubsectorId,
    string? SubsectorCode,
    string DataCompleteness,
    Guid RealMineId,
    Guid? RealPositionId,
    decimal ExactValue,
    decimal ExactWeightPct,
    IReadOnlyList<CompanyExposureMappingItem>? ExposureMappings = null)
{
    public MinimisedPropertyExposureContext? PropertyExposure { get; init; }
}

public sealed record MinimisedPropertyExposureContext(
    string PropertyType,
    string ValuationBand,
    string OwnershipBand,
    string RentalIncomeBand,
    string MortgageStatus,
    string MortgageBalanceBand,
    string MortgagePaymentBand);

public sealed record MinimisedFinancialResilienceContext(
    string DebtCommitmentStatus,
    string IncomeStabilityBand,
    string CashBufferBand,
    string DebtServiceCapacityBand);

public sealed record CrystalBallPortfolioSnapshot(
    Guid SnapshotId,
    DateTimeOffset CapturedAt,
    decimal TotalInvestableValue,
    string AssetBand,
    string DenominatorBasis,
    IReadOnlyList<MinimisedHoldingContext> Holdings)
{
    public const string CurrentVersion = "cb-portfolio-v3";
    public string SnapshotVersion { get; init; } = CurrentVersion;
    public MinimisedFinancialResilienceContext? FinancialResilience { get; init; }
}

public sealed record CrystalBallRetrievalResult(
    string SectorTaxonomyVersion,
    IReadOnlyList<SectorTaxonomyItem> Sectors,
    IReadOnlyList<StockMappingItem> MatchedStocks,
    IReadOnlyList<HistoricalEventMatch> HistoricalEvents,
    CrystalBallPortfolioSnapshot? PortfolioSnapshot,
    string DataCoverageStatus);

/// <summary>
/// Deterministic OMM DB retrieval service (CB-107).
/// Fetches authoritative sector taxonomy, stock mappings, historical event references,
/// and minimised member portfolio context without external API calls.
/// </summary>
public interface ICrystalBallRetrievalService
{
    Task<CrystalBallRetrievalResult> RetrieveAsync(
        CrystalBallRetrievalRequest request,
        CancellationToken cancellationToken = default);
}
