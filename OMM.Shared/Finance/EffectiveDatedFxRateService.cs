using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OMM.Shared.Models.Finance;

namespace OMM.Shared.Finance;

public interface IFxRateDbContext
{
    DbSet<FxRateEntity> FxRates { get; }
}

public sealed record FxRateQuote(
    string FromCurrencyCode,
    string ToCurrencyCode,
    decimal Rate,
    DateOnly RateDate,
    TradeFxSourceKind SourceKind,
    string? SourceReference);

public interface IEffectiveDatedFxRateSource
{
    Task<FxRateEntity?> GetLatestAsync(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default);
}

public sealed class EmptyEffectiveDatedFxRateSource : IEffectiveDatedFxRateSource
{
    public Task<FxRateEntity?> GetLatestAsync(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<FxRateEntity?>(null);
}

public sealed class EfEffectiveDatedFxRateSource<TDbContext>(IDbContextFactory<TDbContext> dbContextFactory)
    : IEffectiveDatedFxRateSource
    where TDbContext : DbContext, IFxRateDbContext
{
    public async Task<FxRateEntity?> GetLatestAsync(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.FxRates
            .AsNoTracking()
            .Where(rate => !rate.IsDeleted
                && rate.IsActive
                && rate.FromCurrencyCode == fromCurrencyCode
                && rate.ToCurrencyCode == toCurrencyCode
                && rate.RateDate <= asOfDate)
            .OrderByDescending(rate => rate.RateDate)
            .FirstOrDefaultAsync(cancellationToken);
    }
}

public sealed class EffectiveDatedFxRateService(IEffectiveDatedFxRateSource source)
{
    public async Task<FxRateQuote?> GetQuoteAsync(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        var from = NormalizeCurrencyCode(fromCurrencyCode, nameof(fromCurrencyCode));
        var to = NormalizeCurrencyCode(toCurrencyCode, nameof(toCurrencyCode));
        if (from == to)
        {
            return new FxRateQuote(from, to, 1m, asOfDate, TradeFxSourceKind.SameCurrency, "Same currency");
        }

        var directRate = await source.GetLatestAsync(from, to, asOfDate, cancellationToken);
        var inverseRate = await source.GetLatestAsync(to, from, asOfDate, cancellationToken);
        if (directRate is not null
            && (inverseRate is null || directRate.RateDate >= inverseRate.RateDate))
        {
            return new FxRateQuote(from, to, directRate.Rate, directRate.RateDate, TradeFxSourceKind.AdminReference, directRate.SourceReference);
        }

        if (inverseRate is null)
        {
            return null;
        }

        var invertedRate = decimal.Round(1m / inverseRate.Rate, 8, MidpointRounding.AwayFromZero);
        if (invertedRate <= 0m)
        {
            return null;
        }

        return new FxRateQuote(from, to, invertedRate, inverseRate.RateDate, TradeFxSourceKind.AdminReference, inverseRate.SourceReference);
    }

    private static string NormalizeCurrencyCode(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var code = value.Trim().ToUpperInvariant();
        if (code.Length != 3 || !code.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("Currency codes must contain three ASCII letters.", parameterName);
        }

        return code;
    }
}

public static class EffectiveDatedFxRateServiceCollectionExtensions
{
    public static IServiceCollection AddDbEffectiveDatedFxRateSource<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext, IFxRateDbContext
    {
        services.AddScoped<IEffectiveDatedFxRateSource, EfEffectiveDatedFxRateSource<TDbContext>>();
        services.TryAddScoped<EffectiveDatedFxRateService>();
        return services;
    }
}