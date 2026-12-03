using System.Collections.Concurrent;
using OMM.Public.Models;
using OMM.Shared.Finance;
using OMM.Shared.Models.Finance;

namespace OMM.Public.Services;

public sealed class PortfolioCurrencyDisplayService(EffectiveDatedFxRateService fxRateService)
{
    private static readonly TimeSpan QuoteCacheDuration = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<QuoteKey, CachedQuote> quoteCache = new();

    public async Task<CurrencyDisplayValue> ConvertAsync(
        decimal nativeAmount,
        string? nativeCurrencyCode,
        string? reportingCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        var nativeCode = NormalizeCurrencyCode(nativeCurrencyCode);
        var reportingCode = NormalizeCurrencyCode(reportingCurrencyCode);
        if (nativeCode is null || reportingCode is null)
        {
            return new CurrencyDisplayValue(nativeAmount, nativeCode ?? "", reportingCode ?? "", null, null, null, null, null);
        }

        var quote = await GetQuoteAsync(nativeCode, reportingCode, asOfDate, cancellationToken);
        if (quote is null)
        {
            return new CurrencyDisplayValue(nativeAmount, nativeCode, reportingCode, null, null, null, TradeFxSourceKind.Unavailable, null);
        }

        var converted = decimal.Round(nativeAmount * quote.Rate, 2, MidpointRounding.AwayFromZero);
        return new CurrencyDisplayValue(
            nativeAmount,
            nativeCode,
            reportingCode,
            converted,
            quote.Rate,
            quote.RateDate,
            quote.SourceKind,
            quote.SourceReference);
    }

    private static string? NormalizeCurrencyCode(string? currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            return null;
        }

        var normalized = currencyCode.Trim().ToUpperInvariant();
        return normalized.Length == 3 && normalized.All(char.IsAsciiLetter) ? normalized : null;
    }

    private async Task<FxRateQuote?> GetQuoteAsync(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken)
    {
        var key = new QuoteKey(fromCurrencyCode, toCurrencyCode, asOfDate);
        while (true)
        {
            var now = DateTimeOffset.UtcNow;
            var entry = quoteCache.GetOrAdd(key, _ => CreateCacheEntry(fromCurrencyCode, toCurrencyCode, asOfDate, now, cancellationToken));
            if (entry.ExpiresAt <= now)
            {
                var replacement = CreateCacheEntry(fromCurrencyCode, toCurrencyCode, asOfDate, now, cancellationToken);
                if (!quoteCache.TryUpdate(key, replacement, entry))
                {
                    continue;
                }

                entry = replacement;
            }

            try
            {
                return await entry.Quote.Value.WaitAsync(cancellationToken);
            }
            catch
            {
                ((ICollection<KeyValuePair<QuoteKey, CachedQuote>>)quoteCache).Remove(new(key, entry));
                throw;
            }
        }
    }

    private CachedQuote CreateCacheEntry(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        DateTimeOffset createdAt,
        CancellationToken cancellationToken) => new(
            new Lazy<Task<FxRateQuote?>>(() => fxRateService.GetQuoteAsync(fromCurrencyCode, toCurrencyCode, asOfDate, cancellationToken)),
            createdAt.Add(QuoteCacheDuration));

    private readonly record struct QuoteKey(string FromCurrencyCode, string ToCurrencyCode, DateOnly AsOfDate);

    private sealed record CachedQuote(Lazy<Task<FxRateQuote?>> Quote, DateTimeOffset ExpiresAt);
}