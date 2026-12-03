namespace OMM.Shared.Models.Finance;

/// <summary>How a broker plan handles an underlying market/regulatory charge.</summary>
public enum MarketChargeTreatment
{
    PassThrough,
    Absorbed,
    Custom
}

/// <summary>Declarative effective-dated market or regulatory fee rule.</summary>
public sealed record MarketFeeRuleDefinition(
    string RuleCode,
    string Label,
    string CurrencyCode,
    DateOnly EffectiveFrom,
    TradeCostRule Rule,
    int? CountryId = null,
    int? ExchangeId = null,
    int? MarketId = null,
    string? SecurityType = null,
    DateOnly? EffectiveTo = null,
    bool IsActive = true,
    int SortOrder = 100,
    string? SourceReference = null);

/// <summary>Explicit conditional route option on a broker plan (e.g., Cash-upfront vs. Excess-limit).</summary>
public sealed record BrokerPlanRouteOption(
    string RouteCode,
    string Label,
    string? Description = null);

/// <summary>Explicit route- and contract-value-tier rule belonging to a broker plan.</summary>
public sealed record BrokerPlanFeeRuleDefinition(
    TradeCostRule Rule,
    string? RouteCode = null,
    decimal? MinTradeValue = null,
    bool MinInclusive = true,
    decimal? MaxTradeValue = null,
    bool MaxInclusive = true,
    string? SecurityType = null,
    int SortOrder = 10,
    string? SourceReference = null);

/// <summary>Explicit broker-plan disposition for a single market/regulatory charge code.</summary>
public sealed record BrokerPlanMarketChargeOverride(
    string MarketRuleCode,
    MarketChargeTreatment Treatment,
    TradeCostRule? CustomRule = null,
    string? Explanation = null);

/// <summary>Effective-dated broker/platform fee plan with explicit conditional routes and charge treatments.</summary>
public sealed record BrokerPlanDefinition(
    string ProfileCode,
    string DisplayName,
    string CurrencyCode,
    DateOnly EffectiveFrom,
    IReadOnlyList<BrokerPlanFeeRuleDefinition> PlanRules,
    IReadOnlyList<BrokerPlanMarketChargeOverride> MarketChargeOverrides,
    IReadOnlyList<BrokerPlanRouteOption>? AvailableRoutes = null,
    int? CountryId = null,
    int? ExchangeId = null,
    int? MarketId = null,
    DateOnly? EffectiveTo = null,
    bool IsActive = true,
    string? SourceReference = null);

public sealed record TradeScheduleQuery(
    TradeSide Side,
    decimal TradeValue,
    decimal Quantity,
    DateOnly TradeDate,
    string CurrencyCode,
    int? CountryId = null,
    int? ExchangeId = null,
    int? MarketId = null,
    string? SecurityType = null,
    string? BrokerProfileCode = null,
    string? RouteCode = null);

public sealed record TradeCostScheduleCatalog(
    IReadOnlyList<MarketFeeRuleDefinition> MarketRules,
    IReadOnlyList<BrokerPlanDefinition> BrokerPlans)
{
    public static TradeCostScheduleCatalog Empty { get; } = new([], []);
}

public sealed record ResolvedTradeFeeRuleLine(
    int SortOrder,
    string RuleCode,
    string Label,
    TradeCostBasis Basis,
    decimal RateOrAmount,
    decimal EstimatedAmount,
    string CurrencyCode,
    bool IsMarketRegulatoryCharge,
    MarketChargeTreatment? MarketTreatment,
    string? SourceReference,
    string RuleSnapshotJson);

public sealed record AbsorbedMarketChargeNote(
    string RuleCode,
    string Label,
    string? Explanation);

public sealed class ResolvedTradeCostEstimate
{
    public required TradeCostEstimate Estimate { get; init; }
    public bool HasConfiguredSchedule { get; init; }
    public string? AppliedBrokerProfileCode { get; init; }
    public string? AppliedBrokerProfileName { get; init; }
    public string? AppliedRouteCode { get; init; }
    public string? AppliedRouteLabel { get; init; }
    public IReadOnlyList<ResolvedTradeFeeRuleLine> Lines { get; init; } = [];
    public IReadOnlyList<AbsorbedMarketChargeNote> AbsorbedCharges { get; init; } = [];
}

public sealed record TradeFeeLineAdjustmentInput(
    string? RuleCode,
    string Label,
    decimal Amount);

public sealed record TradeFeeSnapshotInput(
    TradeFeeEntryMode Mode,
    decimal? ManualTotalFeeAmount = null,
    IReadOnlyList<TradeFeeLineAdjustmentInput>? Lines = null);

public sealed record MaterializedTradeFeeLine(
    int SortOrder,
    string? RuleCode,
    string Label,
    string? BasisCode,
    decimal? RateOrAmountSnapshot,
    decimal? EstimatedAmount,
    decimal Amount,
    string CurrencyCode,
    TradeFeeLineSource SourceKind,
    bool IsOverridden,
    string? CopiedRuleSnapshotJson);

public sealed record MaterializedTradeSnapshot(
    decimal GrossTradeAmount,
    decimal TotalFeeAmount,
    decimal NetTradeAmount,
    TradeFeeEntryMode FeeEntryMode,
    string? AppliedBrokerProfileCode,
    string? AppliedBrokerProfileName,
    IReadOnlyList<MaterializedTradeFeeLine> FeeLines);
