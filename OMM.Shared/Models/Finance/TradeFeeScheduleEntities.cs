using OMM.Shared.Models.MasterData;

namespace OMM.Shared.Models.Finance;

/// <summary>Effective-dated market or regulatory trade-fee rule maintained by Admin.</summary>
public class MarketTradeFeeRuleEntity : AuditableEntity
{
    public int Id { get; set; }
    public required string RuleCode { get; set; }
    public required string Label { get; set; }
    public int? CountryId { get; set; }
    public int? ExchangeId { get; set; }
    public int? MarketId { get; set; }
    public required string CurrencyCode { get; set; }
    public string? SecurityType { get; set; }

    public TradeCostBasis Basis { get; set; } = TradeCostBasis.TradeValuePercent;
    public decimal RateOrAmount { get; set; }
    public TradeRuleSide AppliesTo { get; set; } = TradeRuleSide.Both;
    public decimal? Minimum { get; set; }
    public decimal? Maximum { get; set; }
    public TradeCostRounding Rounding { get; set; } = TradeCostRounding.NearestCent;
    public string? DependsOnRuleCode { get; set; }
    public decimal? BlockSize { get; set; }

    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int SortOrder { get; set; } = 100;
    public bool IsActive { get; set; } = true;

    public required string SourceReference { get; set; }
    public string? SourceUrl { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Effective-dated broker/platform fee plan maintained by Admin.</summary>
public class BrokerFeePlanEntity : AuditableEntity
{
    public int Id { get; set; }
    public required string ProfileCode { get; set; }
    public required string DisplayName { get; set; }
    public int? CountryId { get; set; }
    public int? ExchangeId { get; set; }
    public int? MarketId { get; set; }
    public required string CurrencyCode { get; set; }

    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;

    public string? SourceReference { get; set; }
    public string? SourceUrl { get; set; }
    public string? Notes { get; set; }

    public ICollection<BrokerFeePlanRuleEntity> PlanRules { get; set; } = new List<BrokerFeePlanRuleEntity>();
    public ICollection<BrokerFeePlanMarketOverrideEntity> MarketChargeOverrides { get; set; } = new List<BrokerFeePlanMarketOverrideEntity>();
}

/// <summary>Explicit conditional route and contract-value tier rule for a broker fee plan.</summary>
public class BrokerFeePlanRuleEntity
{
    public int Id { get; set; }
    public int BrokerFeePlanId { get; set; }
    public string? RouteCode { get; set; }
    public string? RouteLabel { get; set; }

    public required string RuleCode { get; set; }
    public required string Label { get; set; }
    public TradeCostBasis Basis { get; set; } = TradeCostBasis.TradeValuePercent;
    public decimal RateOrAmount { get; set; }
    public TradeRuleSide AppliesTo { get; set; } = TradeRuleSide.Both;
    public decimal? Minimum { get; set; }
    public decimal? Maximum { get; set; }
    public TradeCostRounding Rounding { get; set; } = TradeCostRounding.NearestCent;
    public string? DependsOnRuleCode { get; set; }
    public decimal? BlockSize { get; set; }

    public decimal? MinTradeValue { get; set; }
    public bool MinInclusive { get; set; } = true;
    public decimal? MaxTradeValue { get; set; }
    public bool MaxInclusive { get; set; } = true;
    public string? SecurityType { get; set; }
    public int SortOrder { get; set; } = 10;
    public string? SourceReference { get; set; }

    public BrokerFeePlanEntity BrokerFeePlan { get; set; } = null!;
}

/// <summary>Explicit pass-through, absorbed, or custom disposition for a market charge on a broker plan.</summary>
public class BrokerFeePlanMarketOverrideEntity
{
    public int Id { get; set; }
    public int BrokerFeePlanId { get; set; }
    public required string MarketRuleCode { get; set; }
    public MarketChargeTreatment Treatment { get; set; } = MarketChargeTreatment.PassThrough;

    public string? CustomLabel { get; set; }
    public TradeCostBasis? CustomBasis { get; set; }
    public decimal? CustomRateOrAmount { get; set; }
    public TradeRuleSide? CustomAppliesTo { get; set; }
    public decimal? CustomMinimum { get; set; }
    public decimal? CustomMaximum { get; set; }
    public TradeCostRounding? CustomRounding { get; set; }
    public string? CustomDependsOnRuleCode { get; set; }
    public decimal? CustomBlockSize { get; set; }
    public string? Explanation { get; set; }

    public BrokerFeePlanEntity BrokerFeePlan { get; set; } = null!;
}
