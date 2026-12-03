namespace OMM.Shared.Models.Finance;

/// <summary>Ledger entry type for a member stock or manual-position trade.</summary>
public enum StockTradeEntryType
{
    Buy,
    Sell,
    OpeningBalance
}

/// <summary>Lifecycle status of a trade ledger row; voided rows remain for audit history.</summary>
public enum StockTradeStatus
{
    Active,
    Voided
}

/// <summary>How a member recorded fees for a trade ("Match my contract note").</summary>
public enum TradeFeeEntryMode
{
    Estimated,
    AdjustedLines,
    ManualTotal,
    None
}

/// <summary>Provenance of an individual saved trade-fee line.</summary>
public enum TradeFeeLineSource
{
    Estimated,
    Overridden,
    Manual
}

/// <summary>Provenance of the historical FX snapshot saved on a trade.</summary>
public enum TradeFxSourceKind
{
    SameCurrency,
    AdminReference,
    ManualOverride,
    ManualEntry,
    Unavailable
}
