using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OMM.Admin.Data;
using OMM.Admin.Services.Admin;
using OMM.Public.Models;
using OMM.Shared.Imports;
using OMM.Shared.Models.MasterData;

namespace OMM.Integration.Tests;

public sealed class StockCatalogAliasImportTests
{
    [Fact]
    public async Task Bulk_alias_import_creates_updates_and_rolls_back_stock_aliases()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new MasterDataContextFactory(dbName);
        await SeedReferenceDataAsync(factory);

        var service = new StockCatalogImportService(factory);

        // 1. Insert new listing with two pipe-separated aliases (plus duplicate case variant)
        const string insertCsv = """
            country_code,exchange_code,market_code,symbol,security_type,short_name_en,currency_code,isin_code,is_active,aliases
            MY,BURSA,MAIN,5235SS,StapledSecurity,KLCCP Stapled Group,MYR,MYL5235SS008,true,KLCC REIT|KLCCP|klccp
            """;

        var insertParse = StockCatalogCsvParser.Parse(insertCsv);
        Assert.Empty(insertParse.Errors);

        var insertPreview = await service.PreviewAsync(
            insertParse,
            StockCatalogImportMode.Upsert,
            reconcileMarketId: null,
            new DateOnly(2026, 12, 6),
            TestContext.Current.CancellationToken);

        Assert.True(insertPreview.CanApply);
        Assert.Equal(1, insertPreview.InsertCount);
        var insertRow = Assert.Single(insertPreview.Rows);
        Assert.Equal(["KLCC REIT", "KLCCP"], insertRow.Listing!.Aliases);

        var insertBatchId = await service.ApplyAsync(
            insertParse,
            insertPreview,
            Encoding.UTF8.GetBytes(insertCsv),
            "aliases-insert.csv",
            "Bursa reference",
            new DateOnly(2026, 12, 6),
            "admin-1",
            TestContext.Current.CancellationToken);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            var activeAliases = await db.StockAliases
                .Where(a => a.IsActive)
                .OrderBy(a => a.AliasText)
                .Select(a => a.AliasText)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["KLCC REIT", "KLCCP"], activeAliases);
        }

        // 2. Re-importing same aliases is Unchanged; changing aliases triggers Update
        var unchangedPreview = await service.PreviewAsync(
            insertParse,
            StockCatalogImportMode.Upsert,
            reconcileMarketId: null,
            new DateOnly(2026, 12, 6),
            TestContext.Current.CancellationToken);
        Assert.Equal(1, unchangedPreview.UnchangedCount);

        const string updateCsv = """
            country_code,exchange_code,market_code,symbol,security_type,short_name_en,currency_code,isin_code,is_active,aliases
            MY,BURSA,MAIN,5235SS,StapledSecurity,KLCCP Stapled Group,MYR,MYL5235SS008,true,KLCC Property|KLCCP
            """;

        var updateParse = StockCatalogCsvParser.Parse(updateCsv);
        var updatePreview = await service.PreviewAsync(
            updateParse,
            StockCatalogImportMode.Upsert,
            reconcileMarketId: null,
            new DateOnly(2026, 12, 6),
            TestContext.Current.CancellationToken);
        Assert.Equal(1, updatePreview.UpdateCount);

        var updateBatchId = await service.ApplyAsync(
            updateParse,
            updatePreview,
            Encoding.UTF8.GetBytes(updateCsv),
            "aliases-update.csv",
            "Bursa reference",
            new DateOnly(2026, 12, 6),
            "admin-1",
            TestContext.Current.CancellationToken);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            var activeAliases = await db.StockAliases
                .Where(a => a.IsActive)
                .OrderBy(a => a.AliasText)
                .Select(a => a.AliasText)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["KLCC Property", "KLCCP"], activeAliases);
        }

        // 3. Rolling back update batch restores the prior alias set
        await service.RollbackAsync(updateBatchId, "admin-1", TestContext.Current.CancellationToken);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            var restoredAliases = await db.StockAliases
                .Where(a => a.IsActive)
                .OrderBy(a => a.AliasText)
                .Select(a => a.AliasText)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal(["KLCC REIT", "KLCCP"], restoredAliases);
        }

        // 4. Rolling back insert batch removes all aliases created by it
        await service.RollbackAsync(insertBatchId, "admin-1", TestContext.Current.CancellationToken);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            Assert.Empty(await db.StockAliases.Where(a => a.IsActive).ToListAsync(TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public void KlseStock_GetMatchedAlias_matches_individual_aliases_without_cross_alias_bleed()
    {
        var stock = new KlseStock
        {
            Id = 1,
            StockCode = "5235SS",
            CompanyName = "KLCCP Stapled Group",
            SearchAliases = "KLCC REIT|Petronas Towers"
        };

        Assert.Equal(["KLCC REIT", "Petronas Towers"], stock.GetAliases());
        Assert.Equal("KLCC REIT", stock.GetMatchedAlias("reit"));
        Assert.Equal("Petronas Towers", stock.GetMatchedAlias("petronas"));
        Assert.Null(stock.GetMatchedAlias("REIT Petronas"));
    }

    private static async Task SeedReferenceDataAsync(MasterDataContextFactory factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Countries.Add(new Country
        {
            Id = 1,
            CountryCode = "MY",
            CountryName_EN = "Malaysia",
            CountryName_ZH_TW = "Malaysia",
            CountryName_ZH_CN = "Malaysia",
            DefaultCurrencyCode = "MYR",
            IsActive = true
        });
        db.Exchanges.Add(new Exchange
        {
            Id = 1,
            CountryId = 1,
            ExchangeCode = "BURSA",
            ExchangeName_EN = "Bursa Malaysia",
            ExchangeName_ZH_TW = "Bursa Malaysia",
            ExchangeName_ZH_CN = "Bursa Malaysia",
            IsActive = true
        });
        db.Markets.Add(new Market
        {
            Id = 1,
            ExchangeId = 1,
            MarketCode = "MAIN",
            MarketName_EN = "Main Market",
            MarketName_ZH_TW = "Main Market",
            MarketName_ZH_CN = "Main Market",
            IsActive = true
        });
        db.Currencies.Add(new Currency
        {
            Id = 1,
            Code = "MYR",
            Name_EN = "Malaysian Ringgit",
            IsActive = true
        });
        await db.SaveChangesAsync();
    }

    private sealed class MasterDataContextFactory(string dbName) : IDbContextFactory<MasterDataDbContext>
    {
        public MasterDataDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<MasterDataDbContext>()
                .UseInMemoryDatabase(dbName)
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            return new MasterDataDbContext(options);
        }

        public Task<MasterDataDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
