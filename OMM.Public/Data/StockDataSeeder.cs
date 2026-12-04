using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using OMM.Shared.Models.MasterData;

namespace OMM.Public.Data;

public static class StockDataSeeder
{
    public static async Task SeedAsync(ApplicationDbContext dbContext, string jsonPath, CancellationToken cancellationToken = default)
    {
        if (await dbContext.Stocks.AnyAsync(cancellationToken))
        {
            return;
        }

        await using var stream = File.OpenRead(jsonPath);
        var sourceStocks = await JsonSerializer.DeserializeAsync<List<SourceStock>>(stream, cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Could not read stock seed data from '{jsonPath}'.");

        var markets = await dbContext.Markets
            .Include(market => market.Exchange)
            .ThenInclude(exchange => exchange.Country)
            .ToDictionaryAsync(
                market => BuildMarketKey(
                    market.Exchange.Country.CountryCode,
                    market.Exchange.ExchangeCode,
                    market.MarketCode),
                StringComparer.OrdinalIgnoreCase,
                cancellationToken);

        var stocks = sourceStocks.Select(sourceStock =>
        {
            var marketKey = BuildMarketKey(
                sourceStock.CountryCode ?? "MY",
                sourceStock.ExchangeCode ?? "BURSA",
                sourceStock.MarketCode ?? "MAIN");
            if (!markets.TryGetValue(marketKey, out var market))
            {
                throw new InvalidOperationException(
                    $"Stock seed row '{sourceStock.Code}' references market '{marketKey}', but that market is not configured.");
            }

            return new Stock
            {
                StockCode = sourceStock.Code,
                ShortName_EN = sourceStock.Name,
                MarketId = market.Id,
                ShariahCompliant = false,
                Currency = string.IsNullOrWhiteSpace(sourceStock.Currency)
                    ? market.Exchange.Country.DefaultCurrencyCode
                    : sourceStock.Currency.Trim().ToUpperInvariant(),
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };
        });

        await dbContext.Stocks.AddRangeAsync(stocks, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string BuildMarketKey(string countryCode, string exchangeCode, string marketCode) =>
        string.Join('|', countryCode.Trim().ToUpperInvariant(), exchangeCode.Trim().ToUpperInvariant(), marketCode.Trim().ToUpperInvariant());

    private sealed class SourceStock
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("code")]
        public string Code { get; set; } = string.Empty;

        [JsonPropertyName("countryCode")]
        public string? CountryCode { get; set; }

        [JsonPropertyName("exchangeCode")]
        public string? ExchangeCode { get; set; }

        [JsonPropertyName("marketCode")]
        public string? MarketCode { get; set; }

        [JsonPropertyName("currency")]
        public string? Currency { get; set; }
    }
}
