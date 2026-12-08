using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Public.Services;
using OMM.Shared.Models.Finance;
using OMM.Shared.Models.MasterData;

namespace OMM.Integration.Tests;

public sealed class DividendReceiptServiceTests
{
    [Fact]
    public async Task RecordAsync_persists_multi_component_receipt_with_effective_dated_tax_rule_snapshot()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new TestDbContextFactory(dbName);
        int reitRuleId;
        int exemptRuleId;

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            db.Users.Add(new ApplicationUser { Id = "member-1", UserName = "member1@example.com", Email = "member1@example.com" });
            db.Countries.Add(new Country { Id = 1, CountryCode = "MY", CountryName_EN = "Malaysia", CountryName_ZH_TW = "MY", CountryName_ZH_CN = "MY", DefaultCurrencyCode = "MYR", IsActive = true });
            db.Exchanges.Add(new Exchange { Id = 1, CountryId = 1, ExchangeCode = "BURSA", ExchangeName_EN = "Bursa", ExchangeName_ZH_TW = "Bursa", ExchangeName_ZH_CN = "Bursa", IsActive = true });
            db.Markets.Add(new Market { Id = 1, ExchangeId = 1, MarketCode = "MAIN", MarketName_EN = "Main", MarketName_ZH_TW = "Main", MarketName_ZH_CN = "Main", IsActive = true });
            db.Stocks.Add(new Stock { Id = 1, StockCode = "5235SS", ShortName_EN = "KLCCP Stapled Group", MarketId = 1, Currency = "MYR", SecurityType = StockSecurityType.StapledSecurity, IsActive = true });

            var reitRule = new DividendTaxTreatmentRule
            {
                JurisdictionCode = "MY",
                TaxCategoryCode = "REIT_DISTRIBUTION",
                HolderCategoryCode = "RESIDENT_INDIVIDUAL",
                ResidencyCode = "RESIDENT",
                CalculationMethodCode = "WITHHOLDING",
                RatePercent = 10m,
                EffectiveFrom = new DateOnly(2025, 1, 1),
                SourceReference = "ITA s.109D",
                IsActive = true
            };
            var exemptRule = new DividendTaxTreatmentRule
            {
                JurisdictionCode = "MY",
                TaxCategoryCode = "SINGLE_TIER",
                HolderCategoryCode = "RESIDENT_INDIVIDUAL",
                ResidencyCode = "RESIDENT",
                CalculationMethodCode = "EXEMPT",
                RatePercent = 0m,
                EffectiveFrom = new DateOnly(2025, 1, 1),
                SourceReference = "Single-tier exempt",
                IsActive = true
            };
            db.DividendTaxTreatmentRules.AddRange(reitRule, exemptRule);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            reitRuleId = reitRule.Id;
            exemptRuleId = exemptRule.Id;
        }

        var service = new DividendReceiptService(factory);
        var receiptId = await service.RecordAsync(
            "member-1",
            new RecordDividendReceiptInput(
                StockId: 1,
                DividendDistributionId: null,
                ExDate: new DateOnly(2026, 5, 15),
                RecordDate: new DateOnly(2026, 5, 18),
                PaymentDate: new DateOnly(2026, 6, 1),
                SharesAtRecordDate: 1_000m,
                CurrencyCode: "MYR",
                Notes: "Q1 stapled distribution",
                Components:
                [
                    new DividendReceiptComponentInput("REIT", "KLCC REIT", "REIT_DISTRIBUTION", 0.0800m, 8.00m, "WITHHOLDING", 10m, reitRuleId),
                    new DividendReceiptComponentInput("CORPORATE", "KLCC Property", "SINGLE_TIER", 0.0200m, 0m, "EXEMPT", 0m, exemptRuleId)
                ]),
            TestContext.Current.CancellationToken);

        var recent = await service.GetRecentAsync("member-1", cancellationToken: TestContext.Current.CancellationToken);
        var summary = Assert.Single(recent);
        Assert.Equal(receiptId, summary.Id);
        Assert.Equal(100.00m, summary.GrossAmount);
        Assert.Equal(8.00m, summary.TaxWithheldAmount);
        Assert.Equal(92.00m, summary.NetAmount);

        // Rule outside effective date range must be rejected
        await Assert.ThrowsAsync<ArgumentException>(() => service.RecordAsync(
            "member-1",
            new RecordDividendReceiptInput(
                StockId: 1,
                DividendDistributionId: null,
                ExDate: null,
                RecordDate: null,
                PaymentDate: new DateOnly(2024, 6, 1),
                SharesAtRecordDate: 1_000m,
                CurrencyCode: "MYR",
                Notes: null,
                Components:
                [
                    new DividendReceiptComponentInput("REIT", "KLCC REIT", "REIT_DISTRIBUTION", 0.08m, 8.00m, "WITHHOLDING", 10m, reitRuleId)
                ]),
            TestContext.Current.CancellationToken));
    }

    private sealed class TestDbContextFactory(string databaseName) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName)
                .Options;
            return new ApplicationDbContext(options);
        }

        public Task<ApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
