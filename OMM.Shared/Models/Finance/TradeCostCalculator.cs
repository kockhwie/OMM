namespace OMM.Shared.Models.Finance;

/// <summary>
/// Market-neutral calculation primitives for an estimated trade-cost breakdown.
/// Admin fee templates and broker profiles provide the rules; a member may still
/// replace the estimate with the amounts on their contract note.
/// </summary>
public enum TradeSide { Buy, Sell }
public enum TradeRuleSide { Both, Buy, Sell }
public enum TradeCostBasis { TradeValuePercent, PerUnit, FixedAmount, DependentLinePercent, PerTradeValueBlock }
public enum TradeCostRounding { None, UpToCent, UpToWholeCurrencyUnit, NearestCent, NearestWholeCurrencyUnit }

public sealed record TradeCostRule(
    string Code,
    string Label,
    TradeCostBasis Basis,
    decimal RateOrAmount,
    TradeRuleSide AppliesTo = TradeRuleSide.Both,
    decimal? Minimum = null,
    decimal? Maximum = null,
    TradeCostRounding Rounding = TradeCostRounding.None,
    string? DependsOnRuleCode = null,
    decimal? BlockSize = null);

public sealed record TradeCostLine(string Code, string Label, decimal Amount);

public sealed class TradeCostEstimate
{
    public IReadOnlyList<TradeCostLine> Lines { get; init; } = [];
    public decimal Total => Lines.Sum(line => line.Amount);

    public TradeCostLine? Find(string code) =>
        Lines.FirstOrDefault(line => string.Equals(line.Code, code, StringComparison.OrdinalIgnoreCase));
}

public static class TradeCostCalculator
{
    public static TradeCostEstimate Calculate(
        TradeSide side,
        decimal tradeValue,
        decimal quantity,
        IEnumerable<TradeCostRule> rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tradeValue);
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        ArgumentNullException.ThrowIfNull(rules);

        var lines = new List<TradeCostLine>();
        foreach (var rule in rules)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(rule.RateOrAmount);
            if (rule.Minimum is { } min && rule.Maximum is { } max && min > max)
            {
                throw new ArgumentException($"Rule '{rule.Code}' minimum ({min}) cannot exceed maximum ({max}).", nameof(rules));
            }

            if (!Applies(rule.AppliesTo, side))
            {
                continue;
            }

            decimal amount;
            if (rule.Basis == TradeCostBasis.DependentLinePercent)
            {
                if (string.IsNullOrWhiteSpace(rule.DependsOnRuleCode))
                {
                    throw new ArgumentException($"Dependent rule '{rule.Code}' must specify {nameof(TradeCostRule.DependsOnRuleCode)}.", nameof(rules));
                }

                var baseLine = lines.FirstOrDefault(l =>
                    string.Equals(l.Code, rule.DependsOnRuleCode, StringComparison.OrdinalIgnoreCase));
                if (baseLine is null || baseLine.Amount <= 0m)
                {
                    continue;
                }

                amount = baseLine.Amount * rule.RateOrAmount / 100m;
            }
            else if (rule.Basis == TradeCostBasis.PerTradeValueBlock)
            {
                if (rule.BlockSize is not > 0m)
                {
                    throw new ArgumentException($"Block rule '{rule.Code}' must specify a positive {nameof(TradeCostRule.BlockSize)}.", nameof(rules));
                }

                amount = tradeValue == 0m
                    ? 0m
                    : Math.Ceiling(tradeValue / rule.BlockSize.Value) * rule.RateOrAmount;
            }
            else
            {
                amount = rule.Basis switch
                {
                    TradeCostBasis.TradeValuePercent => tradeValue * rule.RateOrAmount / 100m,
                    TradeCostBasis.PerUnit => quantity * rule.RateOrAmount,
                    TradeCostBasis.FixedAmount => rule.RateOrAmount,
                    _ => throw new ArgumentOutOfRangeException(nameof(rule.Basis), rule.Basis, "Unsupported trade-cost basis.")
                };
            }

            if (rule.Minimum is { } minimum)
            {
                amount = Math.Max(amount, minimum);
            }

            if (rule.Maximum is { } maximum)
            {
                amount = Math.Min(amount, maximum);
            }

            amount = Round(amount, rule.Rounding);
            if (amount > 0m)
            {
                lines.Add(new TradeCostLine(rule.Code, rule.Label, amount));
            }
        }

        return new TradeCostEstimate { Lines = lines };
    }

    private static bool Applies(TradeRuleSide appliesTo, TradeSide side) =>
        appliesTo == TradeRuleSide.Both
        || (appliesTo == TradeRuleSide.Buy && side == TradeSide.Buy)
        || (appliesTo == TradeRuleSide.Sell && side == TradeSide.Sell);

    private static decimal Round(decimal amount, TradeCostRounding rounding) => rounding switch
    {
        TradeCostRounding.None => amount,
        TradeCostRounding.UpToCent => Math.Ceiling(amount * 100m) / 100m,
        TradeCostRounding.UpToWholeCurrencyUnit => Math.Ceiling(amount),
        TradeCostRounding.NearestCent => Math.Round(amount, 2, MidpointRounding.AwayFromZero),
        TradeCostRounding.NearestWholeCurrencyUnit => Math.Round(amount, 0, MidpointRounding.AwayFromZero),
        _ => throw new ArgumentOutOfRangeException(nameof(rounding), rounding, "Unsupported trade-cost rounding.")
    };
}
