using System.Text.Json;
using OMM.Shared.Models.Finance;

namespace OMM.Shared.Finance;

/// <summary>
/// Resolves effective-dated market and broker-plan fee rules, runs <see cref="TradeCostCalculator"/>,
/// and materializes immutable trade and fee-line snapshots.
/// </summary>
public sealed class TradeCostWorkflowService(ITradeCostScheduleSource scheduleSource)
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResolvedTradeCostEstimate> EstimateAsync(
        TradeScheduleQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var catalog = await scheduleSource.GetScheduleCatalogAsync(query, cancellationToken);
        return ResolveEstimate(query, catalog);
    }

    public async Task<IReadOnlyList<BrokerPlanDefinition>> GetAvailableBrokerPlansAsync(
        TradeScheduleQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var catalog = await scheduleSource.GetScheduleCatalogAsync(query, cancellationToken);
        return ResolveAvailableBrokerPlans(query, NormalizeCurrency(query.CurrencyCode), catalog.BrokerPlans);
    }

    public static ResolvedTradeCostEstimate ResolveEstimate(
        TradeScheduleQuery query,
        TradeCostScheduleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentOutOfRangeException.ThrowIfNegative(query.TradeValue);
        ArgumentOutOfRangeException.ThrowIfNegative(query.Quantity);

        var currencyCode = NormalizeCurrency(query.CurrencyCode);
        var applicableMarketRules = ResolveApplicableMarketRules(query, currencyCode, catalog.MarketRules);
        var (selectedPlan, activeRoute) = ResolveBrokerPlan(query, currencyCode, catalog.BrokerPlans);

        var candidateEntries = new List<CandidateRuleEntry>();
        var absorbedCharges = new List<AbsorbedMarketChargeNote>();

        if (selectedPlan is not null)
        {
            foreach (var planRule in selectedPlan.PlanRules)
            {
                if (!MatchesPlanRule(planRule, activeRoute?.RouteCode, query.SecurityType, query.TradeValue))
                {
                    continue;
                }

                candidateEntries.Add(new CandidateRuleEntry(
                    planRule.SortOrder,
                    planRule.Rule,
                    IsMarketRegulatoryCharge: false,
                    MarketTreatment: null,
                    SourceReference: planRule.SourceReference ?? selectedPlan.SourceReference,
                    EffectiveFrom: selectedPlan.EffectiveFrom,
                    EffectiveTo: selectedPlan.EffectiveTo,
                    BrokerProfileCode: selectedPlan.ProfileCode,
                    RouteCode: activeRoute?.RouteCode));
            }
        }

        foreach (var marketRule in applicableMarketRules)
        {
            var overrideRule = selectedPlan?.MarketChargeOverrides.FirstOrDefault(o =>
                string.Equals(o.MarketRuleCode, marketRule.RuleCode, StringComparison.OrdinalIgnoreCase));

            if (selectedPlan is not null && overrideRule is null)
            {
                throw new InvalidOperationException(
                    $"Broker plan '{selectedPlan.ProfileCode}' does not define a treatment for market/regulatory charge '{marketRule.RuleCode}'. Configure an explicit pass-through, absorbed, or custom treatment, or use manual fees.");
            }

            var treatment = overrideRule?.Treatment ?? MarketChargeTreatment.PassThrough;
            if (treatment == MarketChargeTreatment.Absorbed)
            {
                absorbedCharges.Add(new AbsorbedMarketChargeNote(
                    marketRule.RuleCode,
                    marketRule.Label,
                    overrideRule?.Explanation));
                continue;
            }

            var effectiveRule = treatment == MarketChargeTreatment.Custom
                ? overrideRule?.CustomRule ?? throw new InvalidOperationException(
                    $"Broker plan '{selectedPlan?.ProfileCode}' declares Custom treatment for '{marketRule.RuleCode}' without a custom rule.")
                : marketRule.Rule;

            candidateEntries.Add(new CandidateRuleEntry(
                marketRule.SortOrder,
                effectiveRule,
                IsMarketRegulatoryCharge: true,
                MarketTreatment: treatment,
                SourceReference: marketRule.SourceReference,
                EffectiveFrom: marketRule.EffectiveFrom,
                EffectiveTo: marketRule.EffectiveTo,
                BrokerProfileCode: selectedPlan?.ProfileCode,
                RouteCode: activeRoute?.RouteCode));
        }

        // Base rules run before dependent-line rules (such as tax on brokerage).
        var orderedEntries = candidateEntries
            .OrderBy(e => e.Rule.Basis == TradeCostBasis.DependentLinePercent ? 1 : 0)
            .ThenBy(e => e.SortOrder)
            .ThenBy(e => e.Rule.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var estimate = TradeCostCalculator.Calculate(
            query.Side,
            query.TradeValue,
            query.Quantity,
            orderedEntries.Select(e => e.Rule));

        var resolvedLines = new List<ResolvedTradeFeeRuleLine>();
        var lineOrder = 0;
        foreach (var line in estimate.Lines)
        {
            var sourceEntry = orderedEntries.First(e =>
                string.Equals(e.Rule.Code, line.Code, StringComparison.OrdinalIgnoreCase));

            var snapshotJson = JsonSerializer.Serialize(new
            {
                sourceEntry.Rule.Code,
                sourceEntry.Rule.Label,
                Basis = sourceEntry.Rule.Basis.ToString(),
                sourceEntry.Rule.RateOrAmount,
                AppliesTo = sourceEntry.Rule.AppliesTo.ToString(),
                sourceEntry.Rule.Minimum,
                sourceEntry.Rule.Maximum,
                Rounding = sourceEntry.Rule.Rounding.ToString(),
                sourceEntry.Rule.DependsOnRuleCode,
                sourceEntry.Rule.BlockSize,
                sourceEntry.IsMarketRegulatoryCharge,
                MarketTreatment = sourceEntry.MarketTreatment?.ToString(),
                sourceEntry.EffectiveFrom,
                sourceEntry.EffectiveTo,
                sourceEntry.SourceReference,
                sourceEntry.BrokerProfileCode,
                sourceEntry.RouteCode
            }, SnapshotJsonOptions);

            resolvedLines.Add(new ResolvedTradeFeeRuleLine(
                lineOrder++,
                line.Code,
                line.Label,
                sourceEntry.Rule.Basis,
                sourceEntry.Rule.RateOrAmount,
                line.Amount,
                currencyCode,
                sourceEntry.IsMarketRegulatoryCharge,
                sourceEntry.MarketTreatment,
                sourceEntry.SourceReference,
                snapshotJson));
        }

        return new ResolvedTradeCostEstimate
        {
            Estimate = estimate,
            HasConfiguredSchedule = orderedEntries.Count > 0 || absorbedCharges.Count > 0,
            AppliedBrokerProfileCode = selectedPlan?.ProfileCode,
            AppliedBrokerProfileName = selectedPlan?.DisplayName,
            AppliedRouteCode = activeRoute?.RouteCode,
            AppliedRouteLabel = activeRoute?.Label,
            Lines = resolvedLines,
            AbsorbedCharges = absorbedCharges
        };
    }

    public static MaterializedTradeSnapshot MaterializeSnapshot(
        StockTradeEntryType entryType,
        decimal quantity,
        decimal unitPrice,
        string nativeCurrencyCode,
        TradeFeeSnapshotInput feeInput,
        ResolvedTradeCostEstimate? resolvedEstimate = null)
    {
        if (quantity <= 0m)
        {
            throw new ArgumentException("Quantity must be greater than zero.", nameof(quantity));
        }

        if (unitPrice < 0m)
        {
            throw new ArgumentException("Unit price cannot be negative.", nameof(unitPrice));
        }

        ArgumentNullException.ThrowIfNull(feeInput);
        var currencyCode = NormalizeCurrency(nativeCurrencyCode);
        var grossTradeAmount = decimal.Round(quantity * unitPrice, 4, MidpointRounding.AwayFromZero);

        var materializedLines = new List<MaterializedTradeFeeLine>();
        decimal totalFeeAmount;

        switch (feeInput.Mode)
        {
            case TradeFeeEntryMode.None:
                totalFeeAmount = 0m;
                break;

            case TradeFeeEntryMode.ManualTotal:
                if (feeInput.ManualTotalFeeAmount is null or < 0m)
                {
                    throw new ArgumentException("Enter a non-negative manual fee total.", nameof(feeInput));
                }

                totalFeeAmount = decimal.Round(feeInput.ManualTotalFeeAmount.Value, 4, MidpointRounding.AwayFromZero);
                break;

            case TradeFeeEntryMode.Estimated:
                if (resolvedEstimate is null)
                {
                    throw new ArgumentException("An estimated fee schedule is required when using Estimated mode.", nameof(resolvedEstimate));
                }

                foreach (var resolvedLine in resolvedEstimate.Lines)
                {
                    var rounded = decimal.Round(resolvedLine.EstimatedAmount, 4, MidpointRounding.AwayFromZero);
                    materializedLines.Add(new MaterializedTradeFeeLine(
                        resolvedLine.SortOrder,
                        resolvedLine.RuleCode,
                        resolvedLine.Label,
                        resolvedLine.Basis.ToString(),
                        resolvedLine.RateOrAmount,
                        rounded,
                        rounded,
                        currencyCode,
                        TradeFeeLineSource.Estimated,
                        IsOverridden: false,
                        resolvedLine.RuleSnapshotJson));
                }

                totalFeeAmount = materializedLines.Sum(l => l.Amount);
                break;

            case TradeFeeEntryMode.AdjustedLines:
                var adjustedLines = feeInput.Lines ?? [];
                if (adjustedLines.Count == 0 && (feeInput.ManualTotalFeeAmount is null or 0m))
                {
                    totalFeeAmount = 0m;
                    break;
                }

                var sortOrder = 0;
                foreach (var adjustment in adjustedLines)
                {
                    if (string.IsNullOrWhiteSpace(adjustment.Label))
                    {
                        throw new ArgumentException("Each fee line requires a label.", nameof(feeInput));
                    }

                    if (adjustment.Amount < 0m)
                    {
                        throw new ArgumentException($"Fee line '{adjustment.Label}' cannot be negative.", nameof(feeInput));
                    }

                    var label = adjustment.Label.Trim();
                    if (label.Length > 200)
                    {
                        throw new ArgumentException("A fee line label cannot exceed 200 characters.", nameof(feeInput));
                    }

                    var amount = decimal.Round(adjustment.Amount, 4, MidpointRounding.AwayFromZero);
                    var resolvedMatch = resolvedEstimate?.Lines.FirstOrDefault(l =>
                        !string.IsNullOrWhiteSpace(adjustment.RuleCode)
                        && string.Equals(l.RuleCode, adjustment.RuleCode, StringComparison.OrdinalIgnoreCase));

                    if (resolvedMatch is not null)
                    {
                        var estimated = decimal.Round(resolvedMatch.EstimatedAmount, 4, MidpointRounding.AwayFromZero);
                        var isOverridden = amount != estimated
                            || !string.Equals(label, resolvedMatch.Label, StringComparison.Ordinal);

                        materializedLines.Add(new MaterializedTradeFeeLine(
                            sortOrder++,
                            resolvedMatch.RuleCode,
                            label,
                            resolvedMatch.Basis.ToString(),
                            resolvedMatch.RateOrAmount,
                            estimated,
                            amount,
                            currencyCode,
                            isOverridden ? TradeFeeLineSource.Overridden : TradeFeeLineSource.Estimated,
                            isOverridden,
                            resolvedMatch.RuleSnapshotJson));
                    }
                    else
                    {
                        var ruleCode = string.IsNullOrWhiteSpace(adjustment.RuleCode)
                            ? null
                            : adjustment.RuleCode.Trim().ToUpperInvariant();

                        materializedLines.Add(new MaterializedTradeFeeLine(
                            sortOrder++,
                            ruleCode,
                            label,
                            BasisCode: "Manual",
                            RateOrAmountSnapshot: null,
                            EstimatedAmount: null,
                            Amount: amount,
                            CurrencyCode: currencyCode,
                            SourceKind: TradeFeeLineSource.Manual,
                            IsOverridden: true,
                            CopiedRuleSnapshotJson: null));
                    }
                }

                totalFeeAmount = materializedLines.Sum(l => l.Amount);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(feeInput), feeInput.Mode, "Unsupported fee entry mode.");
        }

        decimal netTradeAmount;
        if (entryType == StockTradeEntryType.Sell)
        {
            if (totalFeeAmount > grossTradeAmount)
            {
                throw new ArgumentException("Total fees on a sell trade cannot exceed the gross trade value.", nameof(feeInput));
            }

            netTradeAmount = grossTradeAmount - totalFeeAmount;
        }
        else
        {
            netTradeAmount = grossTradeAmount + totalFeeAmount;
        }

        return new MaterializedTradeSnapshot(
            grossTradeAmount,
            totalFeeAmount,
            netTradeAmount,
            feeInput.Mode,
            resolvedEstimate?.AppliedBrokerProfileCode,
            resolvedEstimate?.AppliedBrokerProfileName,
            materializedLines);
    }

    private static List<MarketFeeRuleDefinition> ResolveApplicableMarketRules(
        TradeScheduleQuery query,
        string currencyCode,
        IReadOnlyList<MarketFeeRuleDefinition> marketRules)
    {
        return
        [
            .. marketRules
                .Where(r => r.IsActive
                    && r.EffectiveFrom <= query.TradeDate
                    && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= query.TradeDate)
                    && string.Equals(r.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase)
                    && (!r.CountryId.HasValue || r.CountryId == query.CountryId)
                    && (!r.ExchangeId.HasValue || r.ExchangeId == query.ExchangeId)
                    && (!r.MarketId.HasValue || r.MarketId == query.MarketId)
                    && (string.IsNullOrWhiteSpace(r.SecurityType)
                        || string.Equals(r.SecurityType, query.SecurityType, StringComparison.OrdinalIgnoreCase)))
                .GroupBy(r => r.RuleCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => g
                    .OrderByDescending(r =>
                        (r.MarketId.HasValue ? 4 : 0)
                        + (r.ExchangeId.HasValue ? 2 : 0)
                        + (r.CountryId.HasValue ? 1 : 0)
                        + (!string.IsNullOrWhiteSpace(r.SecurityType) ? 1 : 0))
                    .ThenByDescending(r => r.EffectiveFrom)
                    .First())
                .OrderBy(r => r.SortOrder)
        ];
    }

    private static (BrokerPlanDefinition? Plan, BrokerPlanRouteOption? Route) ResolveBrokerPlan(
        TradeScheduleQuery query,
        string currencyCode,
        IReadOnlyList<BrokerPlanDefinition> brokerPlans)
    {
        var applicablePlans = ResolveAvailableBrokerPlans(query, currencyCode, brokerPlans);
        if (string.IsNullOrWhiteSpace(query.BrokerProfileCode))
        {
            return (null, null);
        }

        var plan = applicablePlans
            .FirstOrDefault(p => string.Equals(
                p.ProfileCode,
                query.BrokerProfileCode.Trim(),
                StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(
                $"Broker plan '{query.BrokerProfileCode}' is not configured or active for {currencyCode} on {query.TradeDate:yyyy-MM-dd}.",
                nameof(query));

        var routes = plan.AvailableRoutes ?? [];
        if (routes.Count == 0)
        {
            return (plan, null);
        }

        if (string.IsNullOrWhiteSpace(query.RouteCode))
        {
            if (routes.Count == 1)
            {
                return (plan, routes[0]);
            }

            throw new ArgumentException(
                $"Select an execution route for broker plan '{plan.DisplayName}'.",
                nameof(query));
        }

        var matchedRoute = routes.FirstOrDefault(r =>
            string.Equals(r.RouteCode, query.RouteCode.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException(
                $"Route '{query.RouteCode}' is not valid for broker plan '{plan.DisplayName}'.",
                nameof(query));

        return (plan, matchedRoute);
    }

    private static BrokerPlanDefinition[] ResolveAvailableBrokerPlans(
        TradeScheduleQuery query,
        string currencyCode,
        IReadOnlyList<BrokerPlanDefinition> brokerPlans) =>
        [
            .. brokerPlans
                .Where(p => p.IsActive
                    && p.EffectiveFrom <= query.TradeDate
                    && (!p.EffectiveTo.HasValue || p.EffectiveTo.Value >= query.TradeDate)
                    && string.Equals(p.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase)
                    && (!p.CountryId.HasValue || p.CountryId == query.CountryId)
                    && (!p.ExchangeId.HasValue || p.ExchangeId == query.ExchangeId)
                    && (!p.MarketId.HasValue || p.MarketId == query.MarketId))
                .GroupBy(p => p.ProfileCode, StringComparer.OrdinalIgnoreCase)
                .Select(g => g
                    .OrderByDescending(p => p.EffectiveFrom)
                    .First())
                .OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
        ];

    private static bool MatchesPlanRule(
        BrokerPlanFeeRuleDefinition rule,
        string? routeCode,
        string? securityType,
        decimal tradeValue)
    {
        if (!string.IsNullOrWhiteSpace(rule.RouteCode)
            && !string.Equals(rule.RouteCode, routeCode, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(rule.SecurityType)
            && !string.Equals(rule.SecurityType, securityType, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (rule.MinTradeValue is { } minVal)
        {
            if (rule.MinInclusive ? tradeValue < minVal : tradeValue <= minVal)
            {
                return false;
            }
        }

        if (rule.MaxTradeValue is { } maxVal)
        {
            if (rule.MaxInclusive ? tradeValue > maxVal : tradeValue >= maxVal)
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeCurrency(string currencyCode)
    {
        var normalized = (currencyCode ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length != 3)
        {
            throw new ArgumentException("A three-letter currency code is required.", nameof(currencyCode));
        }

        return normalized;
    }

    private sealed record CandidateRuleEntry(
        int SortOrder,
        TradeCostRule Rule,
        bool IsMarketRegulatoryCharge,
        MarketChargeTreatment? MarketTreatment,
        string? SourceReference,
        DateOnly EffectiveFrom,
        DateOnly? EffectiveTo,
        string? BrokerProfileCode,
        string? RouteCode);
}
