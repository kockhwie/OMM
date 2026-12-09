using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Public.Models;
using OMM.Public.Services;
using OMM.Shared.Finance;
using OMM.Shared.Models.Finance;
using OMM.Shared.Models.MasterData;

namespace OMM.Integration.Tests;

public sealed class TradeLedgerServiceTests
{
    private static readonly DateOnly Effective2024 = new(2024, 1, 1);
    private static readonly DateOnly Effective2025 = new(2025, 5, 14);

    [Fact]
    public void ResolveEstimate_models_bursa_market_charges_and_hlebroking_value_and_flexi_routes()
    {
        var catalog = CreateBursaSampleCatalog();

        // HLeBroking Value Trade: 0.08% (min RM8) + Clearing 0.03% + Stamp RM1.50/RM1000 + SST 8% of brokerage
        var valueEstimate = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(
                TradeSide.Buy,
                TradeValue: 20_000m,
                Quantity: 1_000m,
                TradeDate: new DateOnly(2026, 6, 15),
                CurrencyCode: "MYR",
                CountryId: 1,
                ExchangeId: 1,
                MarketId: 1,
                BrokerProfileCode: "HLE_VALUE"),
            catalog);

        Assert.True(valueEstimate.HasConfiguredSchedule);
        Assert.Equal(16.00m, valueEstimate.Estimate.Find("BROKERAGE")!.Amount);
        Assert.Equal(6.00m, valueEstimate.Estimate.Find("CLEARING")!.Amount);
        Assert.Equal(30.00m, valueEstimate.Estimate.Find("STAMP")!.Amount);
        Assert.Equal(1.28m, valueEstimate.Estimate.Find("SST")!.Amount);
        Assert.Equal(53.28m, valueEstimate.Estimate.Total);

        // HLeBroking Flexi Trade requires explicit route when multiple routes exist
        Assert.Throws<ArgumentException>(() => TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(
                TradeSide.Buy,
                TradeValue: 50_000m,
                Quantity: 1_000m,
                TradeDate: new DateOnly(2026, 6, 15),
                CurrencyCode: "MYR",
                CountryId: 1,
                ExchangeId: 1,
                MarketId: 1,
                BrokerProfileCode: "HLE_FLEXI"),
            catalog));

        // Cash-upfront route: 0.08%
        var flexiCash = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(
                TradeSide.Buy,
                TradeValue: 50_000m,
                Quantity: 1_000m,
                TradeDate: new DateOnly(2026, 6, 15),
                CurrencyCode: "MYR",
                CountryId: 1,
                ExchangeId: 1,
                MarketId: 1,
                BrokerProfileCode: "HLE_FLEXI",
                RouteCode: "CASH_UPFRONT"),
            catalog);
        Assert.Equal(40.00m, flexiCash.Estimate.Find("BROKERAGE")!.Amount);

        // Excess-limit route <= 100,000: 0.38%
        var flexiExcessSmall = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(
                TradeSide.Buy,
                TradeValue: 50_000m,
                Quantity: 1_000m,
                TradeDate: new DateOnly(2026, 6, 15),
                CurrencyCode: "MYR",
                CountryId: 1,
                ExchangeId: 1,
                MarketId: 1,
                BrokerProfileCode: "HLE_FLEXI",
                RouteCode: "EXCESS_LIMIT"),
            catalog);
        Assert.Equal(190.00m, flexiExcessSmall.Estimate.Find("BROKERAGE")!.Amount);

        // Excess-limit route > 100,000: 0.18%
        var flexiExcessLarge = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(
                TradeSide.Buy,
                TradeValue: 150_000m,
                Quantity: 1_000m,
                TradeDate: new DateOnly(2026, 6, 15),
                CurrencyCode: "MYR",
                CountryId: 1,
                ExchangeId: 1,
                MarketId: 1,
                BrokerProfileCode: "HLE_FLEXI",
                RouteCode: "EXCESS_LIMIT"),
            catalog);
        Assert.Equal(270.00m, flexiExcessLarge.Estimate.Find("BROKERAGE")!.Amount);
    }

    [Fact]
    public void ResolveEstimate_respects_effective_dates_and_broker_market_charge_treatments()
    {
        var catalog = new TradeCostScheduleCatalog(
            MarketRules:
            [
                new MarketFeeRuleDefinition(
                    "SEC",
                    "SEC Section 31 fee",
                    "USD",
                    Effective2024,
                    new TradeCostRule("SEC", "SEC Section 31 fee", TradeCostBasis.TradeValuePercent, 0.00278m, TradeRuleSide.Sell, Rounding: TradeCostRounding.UpToCent),
                    CountryId: 2,
                    EffectiveTo: Effective2025.AddDays(-1)),
                new MarketFeeRuleDefinition(
                    "SEC",
                    "SEC Section 31 fee",
                    "USD",
                    Effective2025,
                    new TradeCostRule("SEC", "SEC Section 31 fee", TradeCostBasis.TradeValuePercent, 0.00100m, TradeRuleSide.Sell, Rounding: TradeCostRounding.UpToCent),
                    CountryId: 2),
                new MarketFeeRuleDefinition(
                    "TAF",
                    "FINRA TAF",
                    "USD",
                    Effective2024,
                    new TradeCostRule("TAF", "FINRA TAF", TradeCostBasis.PerUnit, 0.000195m, TradeRuleSide.Sell, Minimum: 0.01m, Maximum: 9.79m, Rounding: TradeCostRounding.UpToCent),
                    CountryId: 2)
            ],
            BrokerPlans:
            [
                new BrokerPlanDefinition(
                    "US_CUSTOM",
                    "US Custom Plan",
                    "USD",
                    Effective2024,
                    PlanRules:
                    [
                        new BrokerPlanFeeRuleDefinition(
                            new TradeCostRule("COMM", "Broker commission", TradeCostBasis.FixedAmount, 1.00m, TradeRuleSide.Both))
                    ],
                    MarketChargeOverrides:
                    [
                        new BrokerPlanMarketChargeOverride("SEC", MarketChargeTreatment.Absorbed, Explanation: "Absorbed by broker"),
                        new BrokerPlanMarketChargeOverride("TAF", MarketChargeTreatment.Custom, new TradeCostRule("TAF", "FINRA TAF (Custom)", TradeCostBasis.FixedAmount, 0.05m, TradeRuleSide.Sell))
                    ],
                    CountryId: 2)
            ]);

        var jan2025 = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(TradeSide.Sell, 10_000m, 100m, new DateOnly(2025, 1, 10), "USD", CountryId: 2),
            catalog);
        Assert.Equal(0.28m, jan2025.Estimate.Find("SEC")!.Amount);
        Assert.Equal(0.02m, jan2025.Estimate.Find("TAF")!.Amount);

        var jul2025 = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(TradeSide.Sell, 10_000m, 100m, new DateOnly(2025, 7, 1), "USD", CountryId: 2),
            catalog);
        Assert.Equal(0.10m, jul2025.Estimate.Find("SEC")!.Amount);
        Assert.Equal(0.02m, jul2025.Estimate.Find("TAF")!.Amount);

        var brokerPlan = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(TradeSide.Sell, 10_000m, 100m, new DateOnly(2025, 7, 1), "USD", CountryId: 2, BrokerProfileCode: "US_CUSTOM"),
            catalog);
        Assert.Equal(1.00m, brokerPlan.Estimate.Find("COMM")!.Amount);
        Assert.Equal(0.05m, brokerPlan.Estimate.Find("TAF")!.Amount);
        Assert.Null(brokerPlan.Estimate.Find("SEC"));
        var absorbedCharge = Assert.Single(brokerPlan.AbsorbedCharges);
        Assert.Equal("SEC", absorbedCharge.RuleCode);
        Assert.Equal(1.05m, brokerPlan.Estimate.Total);
    }

    [Fact]
    public void MaterializeSnapshot_supports_manual_total_and_line_overrides_without_mutating_estimates()
    {
        var catalog = CreateBursaSampleCatalog();

        var resolved = TradeCostWorkflowService.ResolveEstimate(
            new TradeScheduleQuery(
                TradeSide.Buy,
                20_000m,
                1_000m,
                new DateOnly(2026, 6, 15),
                "MYR",
                CountryId: 1,
                ExchangeId: 1,
                MarketId: 1,
                BrokerProfileCode: "HLE_VALUE"),
            catalog);

        var adjusted = TradeCostWorkflowService.MaterializeSnapshot(
            StockTradeEntryType.Buy,
            quantity: 1_000m,
            unitPrice: 20m,
            nativeCurrencyCode: "MYR",
            new TradeFeeSnapshotInput(
                TradeFeeEntryMode.AdjustedLines,
                Lines:
                [
                    new TradeFeeLineAdjustmentInput("BROKERAGE", "Brokerage", 18.00m),
                    new TradeFeeLineAdjustmentInput("CLEARING", "Clearing fee", 6.00m),
                    new TradeFeeLineAdjustmentInput(null, "Contract stamp extra", 2.00m)
                ]),
            resolved);

        Assert.Equal(20_000m, adjusted.GrossTradeAmount);
        Assert.Equal(26.00m, adjusted.TotalFeeAmount);
        Assert.Equal(20_026.00m, adjusted.NetTradeAmount);

        var brokerageLine = adjusted.FeeLines[0];
        Assert.Equal(16.00m, brokerageLine.EstimatedAmount);
        Assert.Equal(18.00m, brokerageLine.Amount);
        Assert.Equal(TradeFeeLineSource.Overridden, brokerageLine.SourceKind);
        Assert.True(brokerageLine.IsOverridden);

        var clearingLine = adjusted.FeeLines[1];
        Assert.Equal(TradeFeeLineSource.Estimated, clearingLine.SourceKind);
        Assert.False(clearingLine.IsOverridden);

        var customLine = adjusted.FeeLines[2];
        Assert.Null(customLine.EstimatedAmount);
        Assert.Equal(TradeFeeLineSource.Manual, customLine.SourceKind);
        Assert.True(customLine.IsOverridden);

        // ManualTotal works even when no schedule exists
        var manualTotal = TradeCostWorkflowService.MaterializeSnapshot(
            StockTradeEntryType.Sell,
            quantity: 100m,
            unitPrice: 50m,
            nativeCurrencyCode: "USD",
            new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 7.50m));

        Assert.Equal(5_000m, manualTotal.GrossTradeAmount);
        Assert.Equal(7.50m, manualTotal.TotalFeeAmount);
        Assert.Equal(4_992.50m, manualTotal.NetTradeAmount);
        Assert.Empty(manualTotal.FeeLines);
    }

    [Fact]
    public void WacCalculator_calculates_partial_sells_and_recalculates_after_void()
    {
        var openingId = Guid.NewGuid();
        var buyId = Guid.NewGuid();
        var sellId = Guid.NewGuid();

        var initialTrades = new List<StockTradeLedgerItem>
        {
            new(openingId, StockTradeEntryType.OpeningBalance, StockTradeStatus.Active, new DateOnly(2026, 1, 10), 100m, 1_000m, 10m, DateTimeOffset.UtcNow.AddDays(-20)),
            new(buyId, StockTradeEntryType.Buy, StockTradeStatus.Active, new DateOnly(2026, 2, 10), 100m, 1_200m, 10m, DateTimeOffset.UtcNow.AddDays(-10)),
            new(sellId, StockTradeEntryType.Sell, StockTradeStatus.Active, new DateOnly(2026, 3, 10), 50m, 700m, 10m, DateTimeOffset.UtcNow.AddDays(-5))
        };

        var beforeVoid = StockTradeWacCalculator.Calculate(initialTrades);
        Assert.Equal(3, beforeVoid.ActiveTradeCount);
        Assert.Equal(0, beforeVoid.VoidedTradeCount);
        Assert.Equal(150m, beforeVoid.SharesHeld);
        Assert.Equal(1_665m, beforeVoid.TotalCostBasis);
        Assert.Equal(11.10m, beforeVoid.WeightedAverageCostPerShare);
        Assert.Equal(135m, beforeVoid.EstimatedRealizedGainLoss);
        Assert.False(beforeVoid.HasInsufficientPosition);

        var afterVoidTrades = new List<StockTradeLedgerItem>
        {
            initialTrades[0],
            initialTrades[1] with { Status = StockTradeStatus.Voided },
            initialTrades[2]
        };

        var afterVoid = StockTradeWacCalculator.Calculate(afterVoidTrades);
        Assert.Equal(2, afterVoid.ActiveTradeCount);
        Assert.Equal(1, afterVoid.VoidedTradeCount);
        Assert.Equal(50m, afterVoid.SharesHeld);
        Assert.Equal(505m, afterVoid.TotalCostBasis);
        Assert.Equal(10.10m, afterVoid.WeightedAverageCostPerShare);
        Assert.Equal(185m, afterVoid.EstimatedRealizedGainLoss);
    }

    [Fact]
    public async Task StockTradeService_enforces_bursa_whole_shares_persists_fx_snapshot_and_recalculates_on_void()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new TestDbContextFactory(dbName);
        await SeedUserAndMarketsAsync(factory);

        var scheduleSource = new InMemoryTradeCostScheduleSource(CreateBursaSampleCatalog());
        var service = new StockTradeService(
            factory,
            new TradeCostWorkflowService(scheduleSource),
            new EffectiveDatedFxRateService(new EmptyEffectiveDatedFxRateSource()));

        // Bursa rejects fractional shares
        await Assert.ThrowsAsync<ArgumentException>(() => service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: null,
                StockId: 101,
                EntryType: StockTradeEntryType.Buy,
                TradeDate: new DateOnly(2026, 6, 15),
                Quantity: 10.5m,
                UnitPrice: 10m,
                NativeCurrencyCode: "MYR",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 8m)),
            cancellationToken: TestContext.Current.CancellationToken));

        // US allows fractional shares and saves immutable FX snapshot
        var usBuy = await service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: null,
                StockId: 202,
                EntryType: StockTradeEntryType.Buy,
                TradeDate: new DateOnly(2026, 6, 15),
                Quantity: 2.5m,
                UnitPrice: 200m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 1.00m),
                FxSnapshot: new StockTradeFxSnapshotInput("MYR", 4.45m, new DateOnly(2026, 6, 15), TradeFxSourceKind.ManualEntry, "Contract note FX")),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(2.5m, usBuy.PositionSummary.SharesHeld);
        Assert.Equal(501.00m, usBuy.PositionSummary.TotalCostBasis);

        // Partial sell 1.0 share @ 240 USD (gross 240, fee 1.00 => net 239)
        var usSell = await service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: null,
                StockId: 202,
                EntryType: StockTradeEntryType.Sell,
                TradeDate: new DateOnly(2026, 7, 1),
                Quantity: 1.0m,
                UnitPrice: 240m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 1.00m)),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1.5m, usSell.PositionSummary.SharesHeld);
        Assert.Equal(200.40m, usSell.PositionSummary.WeightedAverageCostPerShare);
        Assert.Equal(38.60m, usSell.PositionSummary.EstimatedRealizedGainLoss);

        // Void the sell => shares and WAC restore cleanly while keeping voided history row
        var afterVoid = await service.VoidTradeAsync(
            "member-1",
            usSell.TradeId,
            "Entered wrong price",
            TestContext.Current.CancellationToken);
        Assert.Equal(2.5m, afterVoid.SharesHeld);
        Assert.Equal(1, afterVoid.VoidedTradeCount);
        Assert.Equal(0m, afterVoid.EstimatedRealizedGainLoss);

        var ledger = await service.GetPositionLedgerAsync(
            "member-1",
            stockId: 202,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, ledger.Trades.Count);
        var preservedBuy = ledger.Trades.Single(t => t.Id == usBuy.TradeId);
        Assert.Equal("MYR", preservedBuy.FxTargetCurrencyCode);
        Assert.Equal(4.45m, preservedBuy.AppliedFxRate);
        Assert.Equal(2_229.45m, preservedBuy.ConvertedNetAmount);

        var voidedSell = ledger.Trades.Single(t => t.Id == usSell.TradeId);
        Assert.Equal(StockTradeStatus.Voided, voidedSell.Status);
        Assert.NotNull(voidedSell.VoidedAt);
        Assert.Equal("Entered wrong price", voidedSell.VoidReason);
    }

    [Fact]
    public async Task StockTradeService_records_manual_position_ledger_and_enforces_currency_and_member_ownership()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new TestDbContextFactory(dbName);
        await SeedUserAndMarketsAsync(factory);

        var mineId = Guid.NewGuid();
        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            db.Mines.Add(new MineEntity
            {
                Id = mineId,
                UserId = "member-1",
                Name = "Private investment",
                Category = MineCategory.Investments,
                Type = MineType.Others,
                CurrencyId = 2,
                Status = "active",
                UpdatedOn = new DateOnly(2026, 6, 15),
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var service = new StockTradeService(
            factory,
            new TradeCostWorkflowService(new InMemoryTradeCostScheduleSource(new TradeCostScheduleCatalog([], []))),
            new EffectiveDatedFxRateService(new EmptyEffectiveDatedFxRateSource()));

        var openingBalance = await service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: mineId,
                StockId: null,
                EntryType: StockTradeEntryType.OpeningBalance,
                TradeDate: new DateOnly(2026, 6, 15),
                Quantity: 10m,
                UnitPrice: 12.50m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 2.50m),
                FxSnapshot: new StockTradeFxSnapshotInput("MYR", 4.45m, new DateOnly(2026, 6, 15), TradeFxSourceKind.ManualEntry, "Manual position opening balance")
            ),
            TestContext.Current.CancellationToken);

        Assert.Equal(10m, openingBalance.PositionSummary.SharesHeld);
        Assert.Equal(127.50m, openingBalance.PositionSummary.TotalCostBasis);

        await Assert.ThrowsAsync<ArgumentException>(() => service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: mineId,
                StockId: null,
                EntryType: StockTradeEntryType.Buy,
                TradeDate: new DateOnly(2026, 6, 18),
                Quantity: 1m,
                UnitPrice: 14m,
                NativeCurrencyCode: "MYR",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 0m)),
            TestContext.Current.CancellationToken));

        var followUpBuy = await service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: mineId,
                StockId: null,
                EntryType: StockTradeEntryType.Buy,
                TradeDate: new DateOnly(2026, 6, 20),
                Quantity: 5m,
                UnitPrice: 14m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 1m)),
            TestContext.Current.CancellationToken);

        Assert.Equal(15m, followUpBuy.PositionSummary.SharesHeld);
        Assert.Equal(198.50m, followUpBuy.PositionSummary.TotalCostBasis);

        var sell = await service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: mineId,
                StockId: null,
                EntryType: StockTradeEntryType.Sell,
                TradeDate: new DateOnly(2026, 6, 25),
                Quantity: 4m,
                UnitPrice: 16m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 0.50m)),
            TestContext.Current.CancellationToken);

        Assert.Equal(11m, sell.PositionSummary.SharesHeld);
        Assert.Equal(3, sell.PositionSummary.ActiveTradeCount);
        Assert.Equal(-35m, StockTradeWacCalculator.CalculateOverallCashFlowGainLoss(100m, sell.PositionSummary));

        await Assert.ThrowsAsync<ArgumentException>(() => service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: mineId,
                StockId: null,
                EntryType: StockTradeEntryType.Sell,
                TradeDate: new DateOnly(2026, 6, 26),
                Quantity: 12m,
                UnitPrice: 16m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 0m)),
            TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<ArgumentException>(() => service.RecordTradeAsync(
            "another-member",
            new RecordStockTradeInput(
                MineId: mineId,
                StockId: null,
                EntryType: StockTradeEntryType.Sell,
                TradeDate: new DateOnly(2026, 6, 26),
                Quantity: 1m,
                UnitPrice: 16m,
                NativeCurrencyCode: "USD",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.ManualTotal, ManualTotalFeeAmount: 0m)),
            TestContext.Current.CancellationToken));

        var restored = await service.VoidTradeAsync(
            "member-1",
            sell.TradeId,
            "Correcting the manual position sale",
            TestContext.Current.CancellationToken);
        Assert.Equal(15m, restored.SharesHeld);
        Assert.Equal(198.50m, restored.TotalCostBasis);
        Assert.Equal(1, restored.VoidedTradeCount);

        var ledger = await service.GetPositionLedgerAsync(
            "member-1",
            mineId: mineId,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, ledger.Trades.Count);
        Assert.All(ledger.Trades, trade =>
        {
            Assert.Equal(mineId, trade.MineId);
            Assert.Null(trade.StockId);
        });
        var voidedSell = Assert.Single(ledger.Trades, trade => trade.Id == sell.TradeId);
        Assert.Equal(StockTradeStatus.Voided, voidedSell.Status);
        Assert.Equal("Correcting the manual position sale", voidedSell.VoidReason);
        Assert.Equal(0.50m, voidedSell.TotalFeeAmount);
        Assert.Equal(TradeFeeEntryMode.ManualTotal, voidedSell.FeeEntryMode);
        var savedOpeningBalance = Assert.Single(ledger.Trades, trade => trade.Id == openingBalance.TradeId);
        Assert.Equal("USD", savedOpeningBalance.NativeCurrencyCode);
        Assert.Equal("MYR", savedOpeningBalance.FxTargetCurrencyCode);
        Assert.Equal(4.45m, savedOpeningBalance.AppliedFxRate);
        Assert.Equal(TradeFxSourceKind.ManualEntry, savedOpeningBalance.FxSourceKind);
        Assert.Equal("Manual position opening balance", savedOpeningBalance.FxSourceReference);
        Assert.Equal(567.375m, savedOpeningBalance.ConvertedNetAmount);
        Assert.Empty((await service.GetPositionLedgerAsync(
            "another-member",
            mineId: mineId,
            cancellationToken: TestContext.Current.CancellationToken)).Trades);
    }

    [Fact]
    public async Task StockTradeService_filters_broker_plans_uses_stock_security_type_and_persists_route_provenance()
    {
        var dbName = Guid.NewGuid().ToString();
        var factory = new TestDbContextFactory(dbName);
        await SeedUserAndMarketsAsync(factory);

        await using (var db = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken))
        {
            db.Stocks.Add(new Stock
            {
                Id = 102,
                StockCode = "0820EA",
                ShortName_EN = "FBMKLCI-EA",
                MarketId = 1,
                Currency = "MYR",
                SecurityType = StockSecurityType.Etf,
                IsActive = true
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var baseCatalog = CreateBursaSampleCatalog();
        var catalog = new TradeCostScheduleCatalog(
            MarketRules:
            [
                .. baseCatalog.MarketRules,
                new MarketFeeRuleDefinition(
                    "STAMP",
                    "ETF stamp exemption",
                    "MYR",
                    Effective2024,
                    new TradeCostRule("STAMP", "Stamp duty", TradeCostBasis.FixedAmount, 0m, TradeRuleSide.Both),
                    CountryId: 1,
                    ExchangeId: 1,
                    SecurityType: nameof(StockSecurityType.Etf),
                    SortOrder: 30)
            ],
            BrokerPlans: baseCatalog.BrokerPlans);

        var service = new StockTradeService(
            factory,
            new TradeCostWorkflowService(new InMemoryTradeCostScheduleSource(catalog)),
            new EffectiveDatedFxRateService(new EmptyEffectiveDatedFxRateSource()));

        var beforeEffectivePlans = await service.GetAvailableBrokerPlansAsync(
            new StockTradeEstimateInput(102, TradeSide.Buy, new DateOnly(2023, 12, 31), 1_000m, 1.50m, "MYR"),
            TestContext.Current.CancellationToken);
        Assert.Empty(beforeEffectivePlans);

        var availablePlans = await service.GetAvailableBrokerPlansAsync(
            new StockTradeEstimateInput(102, TradeSide.Buy, new DateOnly(2026, 6, 15), 1_000m, 1.50m, "MYR"),
            TestContext.Current.CancellationToken);
        Assert.Equal(2, availablePlans.Count);
        var flexi = Assert.Single(availablePlans, p => p.ProfileCode == "HLE_FLEXI");
        Assert.Equal(2, flexi.AvailableRoutes!.Count);

        // Multi-route plan without RouteCode must be rejected
        await Assert.ThrowsAsync<ArgumentException>(() => service.EstimateCostsAsync(
            new StockTradeEstimateInput(102, TradeSide.Buy, new DateOnly(2026, 6, 15), 1_000m, 10m, "MYR", BrokerProfileCode: "HLE_FLEXI"),
            TestContext.Current.CancellationToken));

        var recorded = await service.RecordTradeAsync(
            "member-1",
            new RecordStockTradeInput(
                MineId: null,
                StockId: 102,
                EntryType: StockTradeEntryType.Buy,
                TradeDate: new DateOnly(2026, 6, 15),
                Quantity: 1_000m,
                UnitPrice: 10m,
                NativeCurrencyCode: "MYR",
                FeeInput: new TradeFeeSnapshotInput(TradeFeeEntryMode.Estimated),
                BrokerProfileCode: "HLE_FLEXI",
                BrokerProfileName: "HLeBroking Flexi Trade",
                RouteCode: "CASH_UPFRONT"),
            TestContext.Current.CancellationToken);

        await using var verifyDb = await factory.CreateDbContextAsync(TestContext.Current.CancellationToken);
        var savedTrade = await verifyDb.StockTrades
            .Include(t => t.FeeLines)
            .SingleAsync(t => t.Id == recorded.TradeId, TestContext.Current.CancellationToken);

        Assert.Equal("HLE_FLEXI", savedTrade.AppliedBrokerProfileCode);
        Assert.Equal("HLeBroking Flexi Trade", savedTrade.AppliedBrokerProfileName);
        Assert.Equal(TradeFeeEntryMode.Estimated, savedTrade.FeeEntryMode);
        // Brokerage 8.00 + Clearing 3.00 + SST 0.64 (ETF stamp override is 0) = 11.64
        Assert.Equal(11.64m, savedTrade.TotalFeeAmount);
        Assert.DoesNotContain(savedTrade.FeeLines, l => l.RuleCode == "STAMP");
        Assert.All(savedTrade.FeeLines, l => Assert.Contains("\"routeCode\":\"CASH_UPFRONT\"", l.CopiedRuleSnapshotJson));
    }

    private static TradeCostScheduleCatalog CreateBursaSampleCatalog() =>
        new(
            MarketRules:
            [
                new MarketFeeRuleDefinition(
                    "CLEARING",
                    "Clearing fee",
                    "MYR",
                    Effective2024,
                    new TradeCostRule("CLEARING", "Clearing fee", TradeCostBasis.TradeValuePercent, 0.03m, TradeRuleSide.Both, Maximum: 1_000m, Rounding: TradeCostRounding.NearestCent),
                    CountryId: 1,
                    ExchangeId: 1,
                    SortOrder: 20),
                new MarketFeeRuleDefinition(
                    "STAMP",
                    "Stamp duty",
                    "MYR",
                    Effective2024,
                    new TradeCostRule("STAMP", "Stamp duty", TradeCostBasis.PerTradeValueBlock, 1.50m, TradeRuleSide.Both, Maximum: 1_000m, BlockSize: 1_000m),
                    CountryId: 1,
                    ExchangeId: 1,
                    SortOrder: 30),
                new MarketFeeRuleDefinition(
                    "SST",
                    "SST on brokerage",
                    "MYR",
                    Effective2024,
                    new TradeCostRule("SST", "SST on brokerage", TradeCostBasis.DependentLinePercent, 8m, TradeRuleSide.Both, Rounding: TradeCostRounding.NearestCent, DependsOnRuleCode: "BROKERAGE"),
                    CountryId: 1,
                    ExchangeId: 1,
                    SortOrder: 40)
            ],
            BrokerPlans:
            [
                new BrokerPlanDefinition(
                    "HLE_VALUE",
                    "HLeBroking Value Trade",
                    "MYR",
                    Effective2024,
                    PlanRules:
                    [
                        new BrokerPlanFeeRuleDefinition(
                            new TradeCostRule("BROKERAGE", "Brokerage", TradeCostBasis.TradeValuePercent, 0.08m, TradeRuleSide.Both, Minimum: 8m, Rounding: TradeCostRounding.NearestCent))
                    ],
                    MarketChargeOverrides:
                    [
                        new BrokerPlanMarketChargeOverride("CLEARING", MarketChargeTreatment.PassThrough),
                        new BrokerPlanMarketChargeOverride("STAMP", MarketChargeTreatment.PassThrough),
                        new BrokerPlanMarketChargeOverride("SST", MarketChargeTreatment.PassThrough)
                    ],
                    CountryId: 1,
                    ExchangeId: 1),
                new BrokerPlanDefinition(
                    "HLE_FLEXI",
                    "HLeBroking Flexi Trade",
                    "MYR",
                    Effective2024,
                    PlanRules:
                    [
                        new BrokerPlanFeeRuleDefinition(
                            new TradeCostRule("BROKERAGE", "Brokerage (Cash-upfront)", TradeCostBasis.TradeValuePercent, 0.08m, TradeRuleSide.Both, Minimum: 8m, Rounding: TradeCostRounding.NearestCent),
                            RouteCode: "CASH_UPFRONT"),
                        new BrokerPlanFeeRuleDefinition(
                            new TradeCostRule("BROKERAGE", "Brokerage (Excess-limit ≤ RM100k)", TradeCostBasis.TradeValuePercent, 0.38m, TradeRuleSide.Both, Minimum: 12m, Rounding: TradeCostRounding.NearestCent),
                            RouteCode: "EXCESS_LIMIT",
                            MaxTradeValue: 100_000m,
                            MaxInclusive: true),
                        new BrokerPlanFeeRuleDefinition(
                            new TradeCostRule("BROKERAGE", "Brokerage (Excess-limit > RM100k)", TradeCostBasis.TradeValuePercent, 0.18m, TradeRuleSide.Both, Minimum: 12m, Rounding: TradeCostRounding.NearestCent),
                            RouteCode: "EXCESS_LIMIT",
                            MinTradeValue: 100_000m,
                            MinInclusive: false)
                    ],
                    MarketChargeOverrides:
                    [
                        new BrokerPlanMarketChargeOverride("CLEARING", MarketChargeTreatment.PassThrough),
                        new BrokerPlanMarketChargeOverride("STAMP", MarketChargeTreatment.PassThrough),
                        new BrokerPlanMarketChargeOverride("SST", MarketChargeTreatment.PassThrough)
                    ],
                    AvailableRoutes:
                    [
                        new BrokerPlanRouteOption("CASH_UPFRONT", "Cash-upfront"),
                        new BrokerPlanRouteOption("EXCESS_LIMIT", "Excess-limit")
                    ],
                    CountryId: 1,
                    ExchangeId: 1)
            ]);

    private static async Task SeedUserAndMarketsAsync(TestDbContextFactory factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Users.Add(new ApplicationUser { Id = "member-1", UserName = "member1@example.com", Email = "member1@example.com" });
        db.Currencies.AddRange(
            new Currency { Id = 1, Code = "MYR", Name_EN = "Malaysian Ringgit", IsActive = true },
            new Currency { Id = 2, Code = "USD", Name_EN = "US Dollar", IsActive = true });
        db.Countries.AddRange(
            new Country { Id = 1, CountryCode = "MY", CountryName_EN = "Malaysia", CountryName_ZH_TW = "MY", CountryName_ZH_CN = "MY", DefaultCurrencyCode = "MYR", IsActive = true },
            new Country { Id = 2, CountryCode = "US", CountryName_EN = "United States", CountryName_ZH_TW = "US", CountryName_ZH_CN = "US", DefaultCurrencyCode = "USD", IsActive = true });
        db.Exchanges.AddRange(
            new Exchange { Id = 1, CountryId = 1, ExchangeCode = "BURSA", ExchangeName_EN = "Bursa Malaysia", ExchangeName_ZH_TW = "Bursa", ExchangeName_ZH_CN = "Bursa", IsActive = true },
            new Exchange { Id = 2, CountryId = 2, ExchangeCode = "NASDAQ", ExchangeName_EN = "Nasdaq", ExchangeName_ZH_TW = "Nasdaq", ExchangeName_ZH_CN = "Nasdaq", IsActive = true });
        db.Markets.AddRange(
            new Market { Id = 1, ExchangeId = 1, MarketCode = "MAIN", MarketName_EN = "Main Market", MarketName_ZH_TW = "Main", MarketName_ZH_CN = "Main", IsActive = true },
            new Market { Id = 2, ExchangeId = 2, MarketCode = "NASDAQ", MarketName_EN = "Nasdaq", MarketName_ZH_TW = "Nasdaq", MarketName_ZH_CN = "Nasdaq", IsActive = true });
        db.Stocks.AddRange(
            new Stock { Id = 101, StockCode = "1155", ShortName_EN = "MAYBANK", MarketId = 1, Currency = "MYR", IsActive = true },
            new Stock { Id = 202, StockCode = "AAPL", ShortName_EN = "Apple Inc.", MarketId = 2, Currency = "USD", IsActive = true });
        await db.SaveChangesAsync();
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
