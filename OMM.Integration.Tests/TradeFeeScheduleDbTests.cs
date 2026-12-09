using Microsoft.EntityFrameworkCore;
using OMM.Admin.Data;
using OMM.Shared.Finance;
using OMM.Shared.Models.Finance;
using OMM.Shared.Models.MasterData;
using PublicDbContext = OMM.Public.Data.ApplicationDbContext;

namespace OMM.Integration.Tests;

public sealed class TradeFeeScheduleDbTests
{
    [Fact]
    public void Public_and_admin_contexts_share_trade_fee_schedule_tables_without_admin_identity_fks()
    {
        var publicOptions = new DbContextOptionsBuilder<PublicDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var adminOptions = new DbContextOptionsBuilder<MasterDataDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        using var publicDb = new PublicDbContext(publicOptions);
        using var adminDb = new MasterDataDbContext(adminOptions);

        Type[] scheduleTypes =
        [
            typeof(FxRateEntity),
            typeof(MarketTradeFeeRuleEntity),
            typeof(BrokerFeePlanEntity),
            typeof(BrokerFeePlanRuleEntity),
            typeof(BrokerFeePlanMarketOverrideEntity)
        ];

        foreach (var type in scheduleTypes)
        {
            var pubEntity = publicDb.Model.FindEntityType(type);
            var admEntity = adminDb.Model.FindEntityType(type);
            Assert.NotNull(pubEntity);
            Assert.NotNull(admEntity);
            Assert.Equal("public", pubEntity!.GetSchema());
            Assert.Equal("public", admEntity!.GetSchema());
            Assert.DoesNotContain(admEntity.GetForeignKeys(), fk =>
                fk.PrincipalEntityType.ClrType.FullName == "OMM.Admin.Data.ApplicationUser");
        }
    }

    [Fact]
    public async Task EffectiveDatedFxRateService_uses_latest_available_quote_and_inverts_only_when_needed()
    {
        var source = new InMemoryFxRateSource(
        [
            new FxRateEntity
            {
                Id = 1,
                FromCurrencyCode = "USD",
                ToCurrencyCode = "MYR",
                Rate = 4.40m,
                RateDate = new DateOnly(2026, 6, 1),
                SourceReference = "June 1 reference"
            },
            new FxRateEntity
            {
                Id = 2,
                FromCurrencyCode = "USD",
                ToCurrencyCode = "MYR",
                Rate = 4.60m,
                RateDate = new DateOnly(2026, 6, 20),
                SourceReference = "Future reference"
            },
            new FxRateEntity
            {
                Id = 3,
                FromCurrencyCode = "MYR",
                ToCurrencyCode = "SGD",
                Rate = 0.30m,
                RateDate = new DateOnly(2026, 6, 10),
                SourceReference = "MYR to SGD reference"
            }
        ]);
        var service = new EffectiveDatedFxRateService(source);

        var direct = await service.GetQuoteAsync("usd", "MYR", new DateOnly(2026, 6, 15), TestContext.Current.CancellationToken);
        Assert.NotNull(direct);
        Assert.Equal(4.40m, direct.Rate);
        Assert.Equal(new DateOnly(2026, 6, 1), direct.RateDate);
        Assert.Equal(TradeFxSourceKind.AdminReference, direct.SourceKind);

        var inverse = await service.GetQuoteAsync("SGD", "MYR", new DateOnly(2026, 6, 15), TestContext.Current.CancellationToken);
        Assert.NotNull(inverse);
        Assert.Equal(3.33333333m, inverse.Rate);
        Assert.Equal(new DateOnly(2026, 6, 10), inverse.RateDate);
        Assert.Equal("MYR to SGD reference", inverse.SourceReference);

        var newestPairRate = new EffectiveDatedFxRateService(new InMemoryFxRateSource(
        [
            new FxRateEntity
            {
                FromCurrencyCode = "USD",
                ToCurrencyCode = "MYR",
                Rate = 4.40m,
                RateDate = new DateOnly(2026, 6, 1),
                SourceReference = "Older direct quote"
            },
            new FxRateEntity
            {
                FromCurrencyCode = "MYR",
                ToCurrencyCode = "USD",
                Rate = 0.22m,
                RateDate = new DateOnly(2026, 6, 10),
                SourceReference = "Newer inverse quote"
            }
        ]));
        var mostRecent = await newestPairRate.GetQuoteAsync("USD", "MYR", new DateOnly(2026, 6, 15), TestContext.Current.CancellationToken);
        Assert.NotNull(mostRecent);
        Assert.Equal(4.54545455m, mostRecent.Rate);
        Assert.Equal(new DateOnly(2026, 6, 10), mostRecent.RateDate);
        Assert.Equal("Newer inverse quote", mostRecent.SourceReference);

        var sameCurrency = await service.GetQuoteAsync("MYR", "MYR", new DateOnly(2026, 6, 15), TestContext.Current.CancellationToken);
        Assert.NotNull(sameCurrency);
        Assert.Equal(1m, sameCurrency.Rate);
        Assert.Equal(TradeFxSourceKind.SameCurrency, sameCurrency.SourceKind);

        Assert.Null(await service.GetQuoteAsync("EUR", "MYR", new DateOnly(2026, 6, 15), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EfTradeCostScheduleSource_loads_effective_dated_rules_and_broker_plans()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new PublicContextFactory(dbName);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            db.MarketTradeFeeRules.AddRange(
                new MarketTradeFeeRuleEntity
                {
                    RuleCode = "SEC",
                    Label = "SEC Section 31 fee",
                    CurrencyCode = "USD",
                    Basis = TradeCostBasis.TradeValuePercent,
                    RateOrAmount = 0.00206m,
                    AppliesTo = TradeRuleSide.Sell,
                    Rounding = TradeCostRounding.UpToCent,
                    EffectiveFrom = new DateOnly(2025, 1, 1),
                    SourceReference = "SEC Advisory",
                    IsActive = true
                },
                new MarketTradeFeeRuleEntity
                {
                    RuleCode = "TAF",
                    Label = "FINRA TAF",
                    CurrencyCode = "USD",
                    Basis = TradeCostBasis.PerUnit,
                    RateOrAmount = 0.000195m,
                    AppliesTo = TradeRuleSide.Sell,
                    Minimum = 0.01m,
                    Maximum = 9.79m,
                    Rounding = TradeCostRounding.UpToCent,
                    EffectiveFrom = new DateOnly(2025, 1, 1),
                    SourceReference = "FINRA Schedule",
                    IsActive = true
                });

            var plan = new BrokerFeePlanEntity
            {
                ProfileCode = "US_ZERO_SEC",
                DisplayName = "US Plan (Absorbs SEC)",
                CurrencyCode = "USD",
                EffectiveFrom = new DateOnly(2025, 1, 1),
                SourceReference = "Broker Schedule",
                IsActive = true
            };
            plan.PlanRules.Add(new BrokerFeePlanRuleEntity
            {
                RuleCode = "COMM",
                Label = "Platform fee",
                Basis = TradeCostBasis.FixedAmount,
                RateOrAmount = 1.00m,
                AppliesTo = TradeRuleSide.Both
            });
            plan.MarketChargeOverrides.Add(new BrokerFeePlanMarketOverrideEntity
            {
                MarketRuleCode = "SEC",
                Treatment = MarketChargeTreatment.Absorbed,
                Explanation = "Absorbed by broker"
            });
            plan.MarketChargeOverrides.Add(new BrokerFeePlanMarketOverrideEntity
            {
                MarketRuleCode = "TAF",
                Treatment = MarketChargeTreatment.PassThrough,
                Explanation = "Passed through by broker"
            });

            db.BrokerFeePlans.Add(plan);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfTradeCostScheduleSource<PublicDbContext>(factory);
        var workflow = new TradeCostWorkflowService(source);

        var estimate = await workflow.EstimateAsync(new TradeScheduleQuery(
            TradeSide.Sell,
            TradeValue: 10_000m,
            Quantity: 100m,
            TradeDate: new DateOnly(2026, 6, 15),
            CurrencyCode: "USD",
            BrokerProfileCode: "US_ZERO_SEC"), TestContext.Current.CancellationToken);

        Assert.True(estimate.HasConfiguredSchedule);
        Assert.Equal(1.00m, estimate.Estimate.Find("COMM")!.Amount);
        Assert.Equal(0.02m, estimate.Estimate.Find("TAF")!.Amount);
        Assert.Null(estimate.Estimate.Find("SEC"));
        Assert.Single(estimate.AbsorbedCharges);
        Assert.Equal(1.02m, estimate.Estimate.Total);
    }

    [Fact]
    public void ResolveEstimate_requires_explicit_broker_treatment_for_each_applicable_market_charge()
    {
        var effectiveFrom = new DateOnly(2025, 1, 1);
        var catalog = new TradeCostScheduleCatalog(
        [
            new MarketFeeRuleDefinition(
                "TAF",
                "FINRA TAF",
                "USD",
                effectiveFrom,
                new TradeCostRule(
                    "TAF",
                    "FINRA TAF",
                    TradeCostBasis.PerUnit,
                    0.000195m,
                    TradeRuleSide.Sell,
                    Minimum: 0.01m,
                    Maximum: 9.79m,
                    Rounding: TradeCostRounding.UpToCent),
                SourceReference: "FINRA Schedule")
        ],
        [
            new BrokerPlanDefinition(
                "US_PLAN",
                "US plan without TAF treatment",
                "USD",
                effectiveFrom,
                [],
                [])
        ]);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            TradeCostWorkflowService.ResolveEstimate(
                new TradeScheduleQuery(
                    TradeSide.Sell,
                    TradeValue: 10_000m,
                    Quantity: 100m,
                    TradeDate: effectiveFrom,
                    CurrencyCode: "USD",
                    BrokerProfileCode: "US_PLAN"),
                catalog));

        Assert.Contains("US_PLAN", exception.Message);
        Assert.Contains("TAF", exception.Message);
        Assert.Contains("explicit pass-through, absorbed, or custom treatment", exception.Message);
    }

    [Fact]
    public async Task EfTradeCostScheduleSource_resolves_multi_route_tiers_and_security_type_eligibility()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new PublicContextFactory(dbName);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            var plan = new BrokerFeePlanEntity
            {
                ProfileCode = "FLEXI_TIERS",
                DisplayName = "Flexi Tiered Plan",
                CurrencyCode = "MYR",
                EffectiveFrom = new DateOnly(2025, 1, 1),
                IsActive = true
            };
            plan.PlanRules.Add(new BrokerFeePlanRuleEntity
            {
                RouteCode = "CASH",
                RouteLabel = "Cash-upfront",
                RuleCode = "BROKERAGE",
                Label = "Brokerage (Cash)",
                Basis = TradeCostBasis.TradeValuePercent,
                RateOrAmount = 0.08m,
                Minimum = 8m,
                Rounding = TradeCostRounding.NearestCent,
                SortOrder = 10
            });
            plan.PlanRules.Add(new BrokerFeePlanRuleEntity
            {
                RouteCode = "EXCESS",
                RouteLabel = "Excess-limit",
                RuleCode = "BROKERAGE",
                Label = "Brokerage (<= 100k)",
                Basis = TradeCostBasis.TradeValuePercent,
                RateOrAmount = 0.38m,
                MaxTradeValue = 100_000m,
                MaxInclusive = true,
                SecurityType = nameof(StockSecurityType.CommonStock),
                Rounding = TradeCostRounding.NearestCent,
                SortOrder = 10
            });
            plan.PlanRules.Add(new BrokerFeePlanRuleEntity
            {
                RouteCode = "EXCESS",
                RouteLabel = "Excess-limit",
                RuleCode = "BROKERAGE",
                Label = "Brokerage (> 100k)",
                Basis = TradeCostBasis.TradeValuePercent,
                RateOrAmount = 0.18m,
                MinTradeValue = 100_000m,
                MinInclusive = false,
                SecurityType = nameof(StockSecurityType.CommonStock),
                Rounding = TradeCostRounding.NearestCent,
                SortOrder = 11
            });

            db.BrokerFeePlans.Add(plan);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var source = new EfTradeCostScheduleSource<PublicDbContext>(factory);
        var workflow = new TradeCostWorkflowService(source);

        var boundaryEstimate = await workflow.EstimateAsync(
            new TradeScheduleQuery(TradeSide.Buy, 100_000m, 1_000m, new DateOnly(2026, 6, 15), "MYR", SecurityType: nameof(StockSecurityType.CommonStock), BrokerProfileCode: "FLEXI_TIERS", RouteCode: "EXCESS"),
            TestContext.Current.CancellationToken);
        Assert.Equal(380.00m, boundaryEstimate.Estimate.Find("BROKERAGE")!.Amount);

        var upperTierEstimate = await workflow.EstimateAsync(
            new TradeScheduleQuery(TradeSide.Buy, 150_000m, 1_000m, new DateOnly(2026, 6, 15), "MYR", SecurityType: nameof(StockSecurityType.CommonStock), BrokerProfileCode: "FLEXI_TIERS", RouteCode: "EXCESS"),
            TestContext.Current.CancellationToken);
        Assert.Equal(270.00m, upperTierEstimate.Estimate.Find("BROKERAGE")!.Amount);

        var nonCommonEstimate = await workflow.EstimateAsync(
            new TradeScheduleQuery(TradeSide.Buy, 150_000m, 1_000m, new DateOnly(2026, 6, 15), "MYR", SecurityType: nameof(StockSecurityType.Etf), BrokerProfileCode: "FLEXI_TIERS", RouteCode: "EXCESS"),
            TestContext.Current.CancellationToken);
        Assert.Null(nonCommonEstimate.Estimate.Find("BROKERAGE"));
    }

    private sealed class PublicContextFactory(string dbName) : IDbContextFactory<PublicDbContext>
    {
        public PublicDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<PublicDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;
            return new PublicDbContext(options);
        }

        public Task<PublicDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }

    private sealed class InMemoryFxRateSource(IReadOnlyList<FxRateEntity> rates) : IEffectiveDatedFxRateSource
    {
        public Task<FxRateEntity?> GetLatestAsync(
            string fromCurrencyCode,
            string toCurrencyCode,
            DateOnly asOfDate,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(rates
                .Where(rate => rate.IsActive
                    && !rate.IsDeleted
                    && rate.FromCurrencyCode == fromCurrencyCode
                    && rate.ToCurrencyCode == toCurrencyCode
                    && rate.RateDate <= asOfDate)
                .OrderByDescending(rate => rate.RateDate)
                .FirstOrDefault());
    }
}
