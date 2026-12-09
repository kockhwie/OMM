using OMM.Shared.Models.Finance;

namespace OMM.Shared.Finance;

public sealed record StockTradeLedgerItem(
    Guid Id,
    StockTradeEntryType EntryType,
    StockTradeStatus Status,
    DateOnly TradeDate,
    decimal Quantity,
    decimal GrossTradeAmount,
    decimal TotalFeeAmount,
    DateTimeOffset CreatedAt);

public sealed record StockTradeWacStep(
    Guid TradeId,
    StockTradeEntryType EntryType,
    DateOnly TradeDate,
    decimal Quantity,
    decimal? EstimatedRealizedGainLoss,
    decimal? CostBasisRemoved,
    decimal RunningSharesHeld,
    decimal RunningTotalCostBasis,
    decimal RunningWacPerShare);

public sealed record StockTradePositionSummary(
    int ActiveTradeCount,
    int VoidedTradeCount,
    decimal SharesHeld,
    decimal TotalCostBasis,
    decimal WeightedAverageCostPerShare,
    decimal RealizedGrossProceeds,
    decimal RealizedCostBasisRemoved,
    decimal TotalBuyFees,
    decimal TotalSellFees,
    decimal EstimatedRealizedGainLoss,
    bool HasInsufficientPosition,
    decimal UnmatchedSoldQuantity,
    IReadOnlyList<StockTradeWacStep> Steps);

/// <summary>
/// Pure weighted-average cost (WAC), estimated realized gain/loss, and overall cash-flow P/L calculator.
/// Replaying active trades recalculates the full position cleanly after partial sells or voids.
/// </summary>
public static class StockTradeWacCalculator
{
    public static StockTradePositionSummary Calculate(IEnumerable<StockTradeLedgerItem> trades)
    {
        ArgumentNullException.ThrowIfNull(trades);

        var allTrades = trades.ToList();
        var voidedCount = allTrades.Count(t => t.Status == StockTradeStatus.Voided);
        var activeTrades = allTrades
            .Where(t => t.Status == StockTradeStatus.Active)
            .OrderBy(t => t.TradeDate)
            .ThenBy(t => EntrySortPriority(t.EntryType))
            .ThenBy(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .ToList();

        var sharesHeld = 0m;
        var totalCostBasis = 0m;
        var realizedGrossProceeds = 0m;
        var realizedCostBasisRemoved = 0m;
        var totalBuyFees = 0m;
        var totalSellFees = 0m;
        var estimatedRealizedGainLoss = 0m;
        var hasInsufficientPosition = false;
        var unmatchedSoldQuantity = 0m;
        var steps = new List<StockTradeWacStep>(activeTrades.Count);

        foreach (var trade in activeTrades)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(trade.Quantity);
            ArgumentOutOfRangeException.ThrowIfNegative(trade.GrossTradeAmount);
            ArgumentOutOfRangeException.ThrowIfNegative(trade.TotalFeeAmount);

            if (trade.EntryType is StockTradeEntryType.OpeningBalance or StockTradeEntryType.Buy)
            {
                var acquisitionCost = trade.GrossTradeAmount + trade.TotalFeeAmount;
                sharesHeld += trade.Quantity;
                totalCostBasis += acquisitionCost;
                totalBuyFees += trade.TotalFeeAmount;

                steps.Add(new StockTradeWacStep(
                    trade.Id,
                    trade.EntryType,
                    trade.TradeDate,
                    trade.Quantity,
                    EstimatedRealizedGainLoss: null,
                    CostBasisRemoved: null,
                    RunningSharesHeld: sharesHeld,
                    RunningTotalCostBasis: totalCostBasis,
                    RunningWacPerShare: sharesHeld > 0m ? totalCostBasis / sharesHeld : 0m));
            }
            else if (trade.EntryType == StockTradeEntryType.Sell)
            {
                decimal costRemoved;
                if (sharesHeld <= 0m)
                {
                    costRemoved = 0m;
                    hasInsufficientPosition = true;
                    unmatchedSoldQuantity += trade.Quantity;
                }
                else if (trade.Quantity > sharesHeld)
                {
                    costRemoved = totalCostBasis;
                    hasInsufficientPosition = true;
                    unmatchedSoldQuantity += trade.Quantity - sharesHeld;
                    sharesHeld = 0m;
                    totalCostBasis = 0m;
                }
                else
                {
                    costRemoved = trade.Quantity == sharesHeld
                        ? totalCostBasis
                        : totalCostBasis * (trade.Quantity / sharesHeld);
                    sharesHeld -= trade.Quantity;
                    totalCostBasis -= costRemoved;
                }

                var netProceeds = trade.GrossTradeAmount - trade.TotalFeeAmount;
                var realized = netProceeds - costRemoved;

                realizedGrossProceeds += trade.GrossTradeAmount;
                realizedCostBasisRemoved += costRemoved;
                totalSellFees += trade.TotalFeeAmount;
                estimatedRealizedGainLoss += realized;

                steps.Add(new StockTradeWacStep(
                    trade.Id,
                    trade.EntryType,
                    trade.TradeDate,
                    trade.Quantity,
                    EstimatedRealizedGainLoss: realized,
                    CostBasisRemoved: costRemoved,
                    RunningSharesHeld: sharesHeld,
                    RunningTotalCostBasis: totalCostBasis,
                    RunningWacPerShare: sharesHeld > 0m ? totalCostBasis / sharesHeld : 0m));
            }
        }

        var finalWac = sharesHeld > 0m ? totalCostBasis / sharesHeld : 0m;
        return new StockTradePositionSummary(
            activeTrades.Count,
            voidedCount,
            sharesHeld,
            totalCostBasis,
            finalWac,
            realizedGrossProceeds,
            realizedCostBasisRemoved,
            totalBuyFees,
            totalSellFees,
            estimatedRealizedGainLoss,
            hasInsufficientPosition,
            unmatchedSoldQuantity,
            steps);
    }

    public static decimal CalculateOverallCashFlowGainLoss(
        decimal currentValue,
        StockTradePositionSummary position)
    {
        ArgumentNullException.ThrowIfNull(position);

        var netSaleProceeds = position.RealizedGrossProceeds - position.TotalSellFees;
        var totalAcquisitionCosts = position.TotalCostBasis + position.RealizedCostBasisRemoved;
        return currentValue + netSaleProceeds - totalAcquisitionCosts;
    }

    private static int EntrySortPriority(StockTradeEntryType entryType) => entryType switch
    {
        StockTradeEntryType.OpeningBalance => 0,
        StockTradeEntryType.Buy => 1,
        StockTradeEntryType.Sell => 2,
        _ => 3
    };
}
