using OMM.Shared.Models.Finance;

namespace OMM.Integration.Tests;

public sealed class TradeCostCalculatorTests
{
    [Fact]
    public void Calculate_uses_only_sell_side_rules_and_rounds_each_charge_as_configured()
    {
        var result = TradeCostCalculator.Calculate(
            TradeSide.Sell,
            tradeValue: 10_000m,
            quantity: 100m,
            [
                new TradeCostRule("SEC", "SEC Section 31 fee", TradeCostBasis.TradeValuePercent, 0.00206m, TradeRuleSide.Sell, Rounding: TradeCostRounding.UpToCent),
                new TradeCostRule("TAF", "FINRA TAF", TradeCostBasis.PerUnit, 0.000195m, TradeRuleSide.Sell, Minimum: 0.01m, Maximum: 9.79m, Rounding: TradeCostRounding.UpToCent),
                new TradeCostRule("BUY_ONLY", "Buy-only fee", TradeCostBasis.FixedAmount, 5m, TradeRuleSide.Buy)
            ]);

        Assert.Equal(0.21m, result.Find("SEC")!.Amount);
        Assert.Equal(0.02m, result.Find("TAF")!.Amount);
        Assert.Null(result.Find("BUY_ONLY"));
        Assert.Equal(0.23m, result.Total);
    }

    [Fact]
    public void Calculate_on_buy_excludes_sell_only_rules_and_includes_buy_and_both_rules()
    {
        var result = TradeCostCalculator.Calculate(
            TradeSide.Buy,
            tradeValue: 5_000m,
            quantity: 10m,
            [
                new TradeCostRule("COMM", "Platform commission", TradeCostBasis.FixedAmount, 1.99m, TradeRuleSide.Both),
                new TradeCostRule("BUY_FEE", "Buy-only fee", TradeCostBasis.TradeValuePercent, 0.1m, TradeRuleSide.Buy),
                new TradeCostRule("SEC", "SEC Section 31 fee", TradeCostBasis.TradeValuePercent, 0.00206m, TradeRuleSide.Sell, Rounding: TradeCostRounding.UpToCent),
                new TradeCostRule("TAF", "FINRA TAF", TradeCostBasis.PerUnit, 0.000195m, TradeRuleSide.Sell, Minimum: 0.01m, Maximum: 9.79m, Rounding: TradeCostRounding.UpToCent)
            ]);

        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(1.99m, result.Find("COMM")!.Amount);
        Assert.Equal(5.00m, result.Find("BUY_FEE")!.Amount);
        Assert.Null(result.Find("SEC"));
        Assert.Null(result.Find("TAF"));
        Assert.Equal(6.99m, result.Total);
    }

    [Fact]
    public void Calculate_applies_minimum_and_maximum_caps_before_rounding()
    {
        var result = TradeCostCalculator.Calculate(
            TradeSide.Buy,
            tradeValue: 2_000m,
            quantity: 100_000m,
            [
                new TradeCostRule("MIN_FLOOR", "Brokerage floor", TradeCostBasis.TradeValuePercent, 0.08m, Minimum: 8m, Maximum: 500m),
                new TradeCostRule("MAX_CAP", "Per-unit cap", TradeCostBasis.PerUnit, 0.000195m, Minimum: 0.01m, Maximum: 9.79m, Rounding: TradeCostRounding.UpToCent),
                new TradeCostRule("IN_RANGE", "Within bounds", TradeCostBasis.TradeValuePercent, 0.5m, Minimum: 5m, Maximum: 50m)
            ]);

        Assert.Equal(8m, result.Find("MIN_FLOOR")!.Amount);
        Assert.Equal(9.79m, result.Find("MAX_CAP")!.Amount);
        Assert.Equal(10m, result.Find("IN_RANGE")!.Amount);
        Assert.Equal(27.79m, result.Total);
    }

    [Fact]
    public void Calculate_supports_none_up_to_cent_and_up_to_whole_currency_unit_rounding()
    {
        var result = TradeCostCalculator.Calculate(
            TradeSide.Buy,
            tradeValue: 1_234m,
            quantity: 1m,
            [
                new TradeCostRule("NONE", "Unrounded", TradeCostBasis.TradeValuePercent, 0.1005m, Rounding: TradeCostRounding.None),
                new TradeCostRule("CENT_UP", "Round up to cent", TradeCostBasis.TradeValuePercent, 0.1005m, Rounding: TradeCostRounding.UpToCent),
                new TradeCostRule("CENT_EXACT", "Exact cent", TradeCostBasis.FixedAmount, 1.24m, Rounding: TradeCostRounding.UpToCent),
                new TradeCostRule("UNIT_UP", "Round up to whole unit", TradeCostBasis.TradeValuePercent, 0.1005m, Rounding: TradeCostRounding.UpToWholeCurrencyUnit),
                new TradeCostRule("UNIT_EXACT", "Exact whole unit", TradeCostBasis.FixedAmount, 2.00m, Rounding: TradeCostRounding.UpToWholeCurrencyUnit)
            ]);

        Assert.Equal(1.24017m, result.Find("NONE")!.Amount);
        Assert.Equal(1.25m, result.Find("CENT_UP")!.Amount);
        Assert.Equal(1.24m, result.Find("CENT_EXACT")!.Amount);
        Assert.Equal(2m, result.Find("UNIT_UP")!.Amount);
        Assert.Equal(2m, result.Find("UNIT_EXACT")!.Amount);
    }

    [Fact]
    public void Calculate_does_not_mutate_input_rules_and_is_repeatable()
    {
        var rules = new List<TradeCostRule>
        {
            new("BROKER", "Brokerage", TradeCostBasis.TradeValuePercent, 0.08m, TradeRuleSide.Both, Minimum: 8m, Rounding: TradeCostRounding.UpToCent),
            new("SELL_REG", "Sell regulatory", TradeCostBasis.PerUnit, 0.0002m, TradeRuleSide.Sell, Minimum: 0.01m, Rounding: TradeCostRounding.UpToCent)
        };
        var snapshot = rules.ToArray();

        var buyEstimate = TradeCostCalculator.Calculate(TradeSide.Buy, tradeValue: 5_000m, quantity: 100m, rules);
        var sellEstimate = TradeCostCalculator.Calculate(TradeSide.Sell, tradeValue: 5_000m, quantity: 100m, rules);

        Assert.Equal(snapshot, rules);
        Assert.Single(buyEstimate.Lines);
        Assert.Equal(8.00m, buyEstimate.Total);
        Assert.Equal(2, sellEstimate.Lines.Count);
        Assert.Equal(8.02m, sellEstimate.Total);
    }

    [Fact]
    public void Calculate_supports_bursa_like_and_us_sell_like_rule_sets()
    {
        TradeCostRule[] bursaLikeRules =
        [
            new("BROKERAGE", "Brokerage", TradeCostBasis.TradeValuePercent, 0.08m, TradeRuleSide.Both, Minimum: 8m, Rounding: TradeCostRounding.UpToCent),
            new("CLEARING", "Clearing fee", TradeCostBasis.TradeValuePercent, 0.03m, TradeRuleSide.Both, Maximum: 1_000m, Rounding: TradeCostRounding.UpToCent),
            new("STAMP", "Stamp duty", TradeCostBasis.TradeValuePercent, 0.10m, TradeRuleSide.Both, Maximum: 1_000m, Rounding: TradeCostRounding.UpToWholeCurrencyUnit)
        ];

        TradeCostRule[] usLikeRules =
        [
            new("COMMISSION", "Broker commission", TradeCostBasis.FixedAmount, 1.00m, TradeRuleSide.Both),
            new("SEC", "SEC Section 31 fee", TradeCostBasis.TradeValuePercent, 0.00206m, TradeRuleSide.Sell, Rounding: TradeCostRounding.UpToCent),
            new("TAF", "FINRA TAF", TradeCostBasis.PerUnit, 0.000195m, TradeRuleSide.Sell, Minimum: 0.01m, Maximum: 9.79m, Rounding: TradeCostRounding.UpToCent)
        ];

        var bursaBuy = TradeCostCalculator.Calculate(TradeSide.Buy, tradeValue: 10_500m, quantity: 1_000m, bursaLikeRules);
        var usSell = TradeCostCalculator.Calculate(TradeSide.Sell, tradeValue: 10_500m, quantity: 100m, usLikeRules);

        Assert.Equal(8.40m, bursaBuy.Find("BROKERAGE")!.Amount);
        Assert.Equal(3.15m, bursaBuy.Find("CLEARING")!.Amount);
        Assert.Equal(11m, bursaBuy.Find("STAMP")!.Amount);
        Assert.Equal(22.55m, bursaBuy.Total);
        Assert.Null(bursaBuy.Find("SEC"));

        Assert.Equal(1.00m, usSell.Find("COMMISSION")!.Amount);
        Assert.Equal(0.22m, usSell.Find("SEC")!.Amount);
        Assert.Equal(0.02m, usSell.Find("TAF")!.Amount);
        Assert.Equal(1.24m, usSell.Total);
        Assert.Null(usSell.Find("STAMP"));
    }
}
