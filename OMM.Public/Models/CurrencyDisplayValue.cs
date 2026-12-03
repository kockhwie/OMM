using OMM.Shared.Models.Finance;

namespace OMM.Public.Models;

public sealed record CurrencyDisplayValue(
    decimal NativeAmount,
    string NativeCurrencyCode,
    string ReportingCurrencyCode,
    decimal? ConvertedAmount,
    decimal? AppliedRate,
    DateOnly? RateDate,
    TradeFxSourceKind? SourceKind,
    string? SourceReference)
{
    public bool IsAvailable => ConvertedAmount.HasValue;
}