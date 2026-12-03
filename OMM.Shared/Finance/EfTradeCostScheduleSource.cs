using Microsoft.EntityFrameworkCore;
using OMM.Shared.Models.Finance;

namespace OMM.Shared.Finance;

public interface ITradeCostScheduleDbContext
{
    DbSet<MarketTradeFeeRuleEntity> MarketTradeFeeRules { get; }
    DbSet<BrokerFeePlanEntity> BrokerFeePlans { get; }
}

/// <summary>
/// Reads active effective-dated market rules and broker plans from the shared PostgreSQL tables.
/// Works with both Public's <c>ApplicationDbContext</c> and Admin's <c>MasterDataDbContext</c>.
/// </summary>
public sealed class EfTradeCostScheduleSource<TDbContext>(IDbContextFactory<TDbContext> dbContextFactory)
    : ITradeCostScheduleSource
    where TDbContext : DbContext, ITradeCostScheduleDbContext
{
    public async Task<TradeCostScheduleCatalog> GetScheduleCatalogAsync(
        TradeScheduleQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var currency = (query.CurrencyCode ?? string.Empty).Trim().ToUpperInvariant();
        if (currency.Length != 3)
        {
            return TradeCostScheduleCatalog.Empty;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var marketRuleEntities = await db.MarketTradeFeeRules
            .AsNoTracking()
            .Where(r => r.IsActive
                && r.CurrencyCode == currency
                && r.EffectiveFrom <= query.TradeDate
                && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= query.TradeDate))
            .OrderBy(r => r.SortOrder)
            .ToListAsync(cancellationToken);

        var brokerPlanEntities = await db.BrokerFeePlans
            .AsNoTracking()
            .Include(p => p.PlanRules)
            .Include(p => p.MarketChargeOverrides)
            .AsSplitQuery()
            .Where(p => p.IsActive
                && p.CurrencyCode == currency
                && p.EffectiveFrom <= query.TradeDate
                && (!p.EffectiveTo.HasValue || p.EffectiveTo.Value >= query.TradeDate))
            .ToListAsync(cancellationToken);

        var marketRules = marketRuleEntities.Select(r => new MarketFeeRuleDefinition(
            r.RuleCode,
            r.Label,
            r.CurrencyCode,
            r.EffectiveFrom,
            new TradeCostRule(
                r.RuleCode,
                r.Label,
                r.Basis,
                r.RateOrAmount,
                r.AppliesTo,
                r.Minimum,
                r.Maximum,
                r.Rounding,
                r.DependsOnRuleCode,
                r.BlockSize),
            r.CountryId,
            r.ExchangeId,
            r.MarketId,
            r.SecurityType,
            r.EffectiveTo,
            r.IsActive,
            r.SortOrder,
            r.SourceReference)).ToList();

        var brokerPlans = brokerPlanEntities.Select(p =>
        {
            var routes = p.PlanRules
                .Where(r => !string.IsNullOrWhiteSpace(r.RouteCode))
                .GroupBy(r => r.RouteCode!, StringComparer.OrdinalIgnoreCase)
                .Select(g => new BrokerPlanRouteOption(
                    g.Key,
                    g.Select(r => r.RouteLabel).FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? g.Key))
                .ToList();

            var planRules = p.PlanRules
                .OrderBy(r => r.SortOrder)
                .Select(r => new BrokerPlanFeeRuleDefinition(
                    new TradeCostRule(
                        r.RuleCode,
                        r.Label,
                        r.Basis,
                        r.RateOrAmount,
                        r.AppliesTo,
                        r.Minimum,
                        r.Maximum,
                        r.Rounding,
                        r.DependsOnRuleCode,
                        r.BlockSize),
                    r.RouteCode,
                    r.MinTradeValue,
                    r.MinInclusive,
                    r.MaxTradeValue,
                    r.MaxInclusive,
                    r.SecurityType,
                    r.SortOrder,
                    r.SourceReference ?? p.SourceReference))
                .ToList();

            var overrides = p.MarketChargeOverrides
                .Select(o => new BrokerPlanMarketChargeOverride(
                    o.MarketRuleCode,
                    o.Treatment,
                    o.Treatment == MarketChargeTreatment.Custom && o.CustomBasis.HasValue && o.CustomRateOrAmount.HasValue
                        ? new TradeCostRule(
                            o.MarketRuleCode,
                            string.IsNullOrWhiteSpace(o.CustomLabel) ? o.MarketRuleCode : o.CustomLabel,
                            o.CustomBasis.Value,
                            o.CustomRateOrAmount.Value,
                            o.CustomAppliesTo ?? TradeRuleSide.Both,
                            o.CustomMinimum,
                            o.CustomMaximum,
                            o.CustomRounding ?? TradeCostRounding.NearestCent,
                            o.CustomDependsOnRuleCode,
                            o.CustomBlockSize)
                        : null,
                    o.Explanation))
                .ToList();

            return new BrokerPlanDefinition(
                p.ProfileCode,
                p.DisplayName,
                p.CurrencyCode,
                p.EffectiveFrom,
                planRules,
                overrides,
                routes,
                p.CountryId,
                p.ExchangeId,
                p.MarketId,
                p.EffectiveTo,
                p.IsActive,
                p.SourceReference);
        }).ToList();

        return new TradeCostScheduleCatalog(marketRules, brokerPlans);
    }
}
