using Dapper;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OMM.Public.Models;
using System.Text.Json;

namespace OMM.Public.Services;

public interface IKlseStockLookupService
{
    /// <summary>Returns active catalogue listings across supported markets. Implementations should cache it —
    /// this gets called once per StockAutosuggest instance, and the list rarely changes
    /// within a session.</summary>
    Task<IReadOnlyList<KlseStock>> GetAllAsync();

    /// <summary>Removes the cached list so the next lookup reloads the configured source.</summary>
    Task RefreshAsync();
}

/// <summary>
/// Default implementation: reads active multi-market stock lookup fields from PostgreSQL once
/// and caches them in memory. The UI contract remains independent of the data provider.
/// </summary>
public sealed class KlseStockLookupService(
    Npgsql.NpgsqlDataSource dataSource,
    IWebHostEnvironment environment,
    IMemoryCache cache,
    IOptions<StockLookupOptions> options) : IKlseStockLookupService
{
    private const string CacheKey = "stock-lookup:active-stocks";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<IReadOnlyList<KlseStock>> GetAllAsync()
    {
        if (cache.TryGetValue(CacheKey, out IReadOnlyList<KlseStock>? cachedStocks))
        {
            return cachedStocks!;
        }

        await _lock.WaitAsync();
        try
        {
            if (cache.TryGetValue(CacheKey, out cachedStocks))
            {
                return cachedStocks!;
            }

            var provider = options.Value.Provider?.Trim();
            var stocks = provider?.ToUpperInvariant() switch
            {
                null or "" or "DATABASE" => await LoadFromDatabaseAsync(),
                "JSON" => await LoadFromJsonAsync(),
                _ => throw new InvalidOperationException(
                    "Invalid StockLookup:Provider. Use 'Database' or 'Json'.")
            };

            cache.Set<IReadOnlyList<KlseStock>>(
                CacheKey,
                stocks,
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(options.Value.CacheDays)
                });

            return stocks;
        }
        finally
        {
            _lock.Release();
        }
    }

    public Task RefreshAsync()
    {
        cache.Remove(CacheKey);
        return Task.CompletedTask;
    }

    private async Task<List<KlseStock>> LoadFromDatabaseAsync()
    {
        const string sql = """
            SELECT s."Id",
                   s."StockCode" AS "Code",
                   s."ShortName_EN" AS "Name",
                   s."Currency" AS "Currency",
                   s."CurrentPrice" AS "CurrentPrice",
                   s."SecurityType" AS "SecurityType",
                   m."MarketName_EN" AS "Market",
                   e."ExchangeCode" AS "ExchangeCode",
                   c."CountryCode" AS "CountryCode",
                   s."CompanyWebsite" AS "WebsiteUrl",
                   CASE WHEN EXISTS (
                       SELECT 1 FROM "StockLogoAsset" logo WHERE logo."StockId" = s."Id"
                   ) THEN '/img/stocks/' || s."Id"::text END AS "LogoUrl",
                   COALESCE(string_agg(DISTINCT a."AliasText", '|'), '') AS "SearchAliases"
            FROM "Stock" s
            INNER JOIN "Market" m ON m."Id" = s."MarketId"
            INNER JOIN "Exchange" e ON e."Id" = m."ExchangeId"
            INNER JOIN "Country" c ON c."Id" = e."CountryId"
            LEFT JOIN "StockAlias" a
              ON a."StockId" = s."Id"
             AND a."IsActive" = TRUE
             AND a."IsDeleted" = FALSE
             AND (a."ValidFrom" IS NULL OR a."ValidFrom" <= CURRENT_DATE)
             AND (a."ValidTo" IS NULL OR a."ValidTo" >= CURRENT_DATE)
            WHERE s."IsDeleted" = FALSE
              AND s."IsActive" = TRUE
              AND m."IsDeleted" = FALSE
              AND m."IsActive" = TRUE
              AND e."IsDeleted" = FALSE
              AND e."IsActive" = TRUE
              AND c."IsDeleted" = FALSE
              AND c."IsActive" = TRUE
            GROUP BY s."Id", s."StockCode", s."ShortName_EN", s."Currency", s."CurrentPrice", s."SecurityType", s."CompanyWebsite", m."MarketName_EN", e."ExchangeCode", c."CountryCode"
            ORDER BY s."StockCode";
            """;

        await using var connection = await dataSource.OpenConnectionAsync();
        var stocks = await connection.QueryAsync<KlseStock>(sql);
        return [.. stocks];
    }

    private async Task<List<KlseStock>> LoadFromJsonAsync()
    {
        var path = Path.Combine(environment.WebRootPath, "data", "klse-stocks.json");
        if (!File.Exists(path))
        {
            return [];
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<KlseStock>>(stream, JsonOptions) ?? [];
    }
}
