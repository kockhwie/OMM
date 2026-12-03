using OMM.Shared.Models.Finance;

namespace OMM.Public.Data.Entities;

/// <summary>
/// Member-owned stock trade or opening-balance ledger row with immutable fee and FX snapshots.
/// Corrected or removed entries are preserved as <see cref="StockTradeStatus.Voided"/> rows.
/// </summary>
public class StockTradeEntity : UserOwnedEntity
{
    public Guid? MineId { get; set; }
    public MineEntity? Mine { get; set; }

    /// <summary>Authoritative catalogue link when trading a listed security; null for manual positions.</summary>
    public int? StockId { get; set; }

    public StockTradeEntryType EntryType { get; set; }
    public StockTradeStatus Status { get; set; } = StockTradeStatus.Active;
    public DateOnly TradeDate { get; set; }

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public required string NativeCurrencyCode { get; set; }

    public decimal GrossTradeAmount { get; set; }
    public decimal TotalFeeAmount { get; set; }
    public decimal NetTradeAmount { get; set; }

    public TradeFeeEntryMode FeeEntryMode { get; set; } = TradeFeeEntryMode.None;
    public string? AppliedBrokerProfileCode { get; set; }
    public string? AppliedBrokerProfileName { get; set; }

    public string? FxTargetCurrencyCode { get; set; }
    public decimal? AppliedFxRate { get; set; }
    public DateOnly? FxRateDate { get; set; }
    public TradeFxSourceKind? FxSourceKind { get; set; }
    public string? FxSourceReference { get; set; }
    public decimal? ConvertedNetAmount { get; set; }

    public Guid? ReplacesTradeId { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
    public string? Notes { get; set; }

    public ICollection<StockTradeFeeLineEntity> FeeLines { get; set; } = new List<StockTradeFeeLineEntity>();
}

/// <summary>
/// Immutable snapshot of a single fee or regulatory line saved with a trade.
/// </summary>
public class StockTradeFeeLineEntity : UserOwnedEntity
{
    public Guid StockTradeId { get; set; }
    public int SortOrder { get; set; }

    public string? RuleCode { get; set; }
    public required string Label { get; set; }
    public string? BasisCode { get; set; }
    public decimal? RateOrAmountSnapshot { get; set; }
    public decimal? EstimatedAmount { get; set; }
    public decimal Amount { get; set; }
    public required string CurrencyCode { get; set; }

    public TradeFeeLineSource SourceKind { get; set; } = TradeFeeLineSource.Manual;
    public bool IsOverridden { get; set; }
    public string? CopiedRuleSnapshotJson { get; set; }

    public StockTradeEntity? Trade { get; set; }
}
