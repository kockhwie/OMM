using Microsoft.EntityFrameworkCore;
using OMM.Admin.Data;
using OMM.Shared.Finance;
using OMM.Shared.Models.Finance;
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
    public async Task EfTradeCostScheduleSource_loads_effective_dated_rules_and_broker_plans()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new PublicContextFactory(dbName);

        await using (var db = await factory.CreateDbContextAsync())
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

            db.BrokerFeePlans.Add(plan);
            await db.SaveChangesAsync();
        }

        var source = new EfTradeCostScheduleSource<PublicDbContext>(factory);
        var workflow = new TradeCostWorkflowService(source);

        var estimate = await workflow.EstimateAsync(new TradeScheduleQuery(
            TradeSide.Sell,
            TradeValue: 10_000m,
            Quantity: 100m,
            TradeDate: new DateOnly(2026, 6, 15),
            CurrencyCode: "USD",
            BrokerProfileCode: "US_ZERO_SEC"));

        Assert.True(estimate.HasConfiguredSchedule);
        Assert.Equal(1.00m, estimate.Estimate.Find("COMM")!.Amount);
        Assert.Equal(0.02m, estimate.Estimate.Find("TAF")!.Amount);
        Assert.Null(estimate.Estimate.Find("SEC"));
        Assert.Single(estimate.AbsorbedCharges);
        Assert.Equal(1.02m, estimate.Estimate.Total);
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
}
