using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Shared.Finance;
using OMM.Shared.Models.Finance;

namespace OMM.Public.Services;

public sealed record StockTradeFxSnapshotInput(
    string? TargetCurrencyCode,
    decimal? AppliedRate,
    DateOnly? RateDate,
    TradeFxSourceKind? SourceKind = null,
    string? SourceReference = null);

public sealed record StockTradeEstimateInput(
    int? StockId,
    TradeSide Side,
    DateOnly TradeDate,
    decimal Quantity,
    decimal UnitPrice,
    string? NativeCurrencyCode = null,
    string? SecurityType = null,
    string? BrokerProfileCode = null,
    string? RouteCode = null);

public sealed record RecordStockTradeInput(
    Guid? MineId,
    int? StockId,
    StockTradeEntryType EntryType,
    DateOnly TradeDate,
    decimal Quantity,
    decimal UnitPrice,
    string NativeCurrencyCode,
    TradeFeeSnapshotInput FeeInput,
    string? SecurityType = null,
    string? BrokerProfileCode = null,
    string? BrokerProfileName = null,
    string? RouteCode = null,
    StockTradeFxSnapshotInput? FxSnapshot = null,
    string? Notes = null);

public sealed record StockTradeFeeLineSummary(
    Guid Id,
    int SortOrder,
    string? RuleCode,
    string Label,
    string? BasisCode,
    decimal? RateOrAmountSnapshot,
    decimal? EstimatedAmount,
    decimal Amount,
    string CurrencyCode,
    TradeFeeLineSource SourceKind,
    bool IsOverridden);

public sealed record StockTradeSummary(
    Guid Id,
    Guid? MineId,
    int? StockId,
    StockTradeEntryType EntryType,
    StockTradeStatus Status,
    DateOnly TradeDate,
    decimal Quantity,
    decimal UnitPrice,
    string NativeCurrencyCode,
    decimal GrossTradeAmount,
    decimal TotalFeeAmount,
    decimal NetTradeAmount,
    TradeFeeEntryMode FeeEntryMode,
    string? AppliedBrokerProfileCode,
    string? AppliedBrokerProfileName,
    string? FxTargetCurrencyCode,
    decimal? AppliedFxRate,
    DateOnly? FxRateDate,
    TradeFxSourceKind? FxSourceKind,
    string? FxSourceReference,
    decimal? ConvertedNetAmount,
    Guid? ReplacesTradeId,
    DateTimeOffset? VoidedAt,
    string? VoidReason,
    string? Notes,
    IReadOnlyList<StockTradeFeeLineSummary> FeeLines);

public sealed record StockTradeRecordResult(
    Guid TradeId,
    StockTradePositionSummary PositionSummary);

public sealed record StockTradeLedgerView(
    IReadOnlyList<StockTradeSummary> Trades,
    StockTradePositionSummary Summary);

public sealed class StockTradeService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    TradeCostWorkflowService workflowService,
    EffectiveDatedFxRateService fxRateService)
{
    public Task<FxRateQuote?> GetFxQuoteAsync(
        string fromCurrencyCode,
        string toCurrencyCode,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default) =>
        fxRateService.GetQuoteAsync(fromCurrencyCode, toCurrencyCode, asOfDate, cancellationToken);

    public async Task<ResolvedTradeCostEstimate> EstimateCostsAsync(
        StockTradeEstimateInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Quantity < 0m || input.UnitPrice < 0m)
        {
            throw new ArgumentException("Quantity and unit price cannot be negative.", nameof(input));
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var scope = await ResolveSecurityScopeAsync(db, input.StockId, input.NativeCurrencyCode, cancellationToken);
        var query = CreateScheduleQuery(input, scope);

        return await workflowService.EstimateAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<BrokerPlanDefinition>> GetAvailableBrokerPlansAsync(
        StockTradeEstimateInput input,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Quantity < 0m || input.UnitPrice < 0m)
        {
            throw new ArgumentException("Quantity and unit price cannot be negative.", nameof(input));
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var scope = await ResolveSecurityScopeAsync(db, input.StockId, input.NativeCurrencyCode, cancellationToken);
        var query = CreateScheduleQuery(input with { BrokerProfileCode = null, RouteCode = null }, scope);

        return await workflowService.GetAvailableBrokerPlansAsync(query, cancellationToken);
    }

    public async Task<StockTradeRecordResult> RecordTradeAsync(
        string userId,
        RecordStockTradeInput input,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await RecordTradeAsync(db, userId, input, cancellationToken);
    }

    internal async Task<StockTradeRecordResult> RecordTradeAsync(
        ApplicationDbContext db,
        string userId,
        RecordStockTradeInput input,
        CancellationToken cancellationToken = default)
    {
        var trade = await BuildAndStageTradeAsync(db, userId, input, excludedTradeIdForPositionCheck: null, replacesTradeId: null, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        var summary = await CalculateSummaryInternalAsync(db, userId, trade.StockId, trade.MineId, cancellationToken);
        return new StockTradeRecordResult(trade.Id, summary);
    }

    public async Task<StockTradePositionSummary> VoidTradeAsync(
        string userId,
        Guid tradeId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("A signed-in member is required to void a trade.", nameof(userId));
        }

        var normalizedReason = NormalizeOptionalText(reason, 300, "Void reason");
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var trade = await db.StockTrades
            .SingleOrDefaultAsync(t => t.Id == tradeId && t.UserId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected trade could not be found.");

        if (trade.Status == StockTradeStatus.Voided)
        {
            throw new InvalidOperationException("This trade has already been voided.");
        }

        trade.Status = StockTradeStatus.Voided;
        trade.VoidedAt = DateTimeOffset.UtcNow;
        trade.VoidReason = normalizedReason;
        trade.ModifiedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return await CalculateSummaryInternalAsync(db, userId, trade.StockId, trade.MineId, cancellationToken);
    }

    public async Task<StockTradeRecordResult> ReplaceTradeAsync(
        string userId,
        Guid tradeIdToVoid,
        RecordStockTradeInput replacementInput,
        string? voidReason = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("A signed-in member is required to replace a trade.", nameof(userId));
        }

        var normalizedReason = NormalizeOptionalText(voidReason, 300, "Void reason");
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(cancellationToken)
                : null;

            var existing = await db.StockTrades
                .SingleOrDefaultAsync(t => t.Id == tradeIdToVoid && t.UserId == userId, cancellationToken)
                ?? throw new KeyNotFoundException("The trade to replace could not be found.");

            if (existing.Status == StockTradeStatus.Voided)
            {
                throw new InvalidOperationException("A voided trade cannot be replaced again.");
            }

            existing.Status = StockTradeStatus.Voided;
            existing.VoidedAt = DateTimeOffset.UtcNow;
            existing.VoidReason = normalizedReason ?? "Replaced by corrected trade entry";
            existing.ModifiedAt = DateTimeOffset.UtcNow;

            var replacement = await BuildAndStageTradeAsync(
                db,
                userId,
                replacementInput,
                excludedTradeIdForPositionCheck: existing.Id,
                replacesTradeId: existing.Id,
                cancellationToken);

            await db.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            var summary = await CalculateSummaryInternalAsync(db, userId, replacement.StockId, replacement.MineId, cancellationToken);
            return new StockTradeRecordResult(replacement.Id, summary);
        });
    }

    public async Task<StockTradeLedgerView> GetPositionLedgerAsync(
        string userId,
        int? stockId = null,
        Guid? mineId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new StockTradeLedgerView([], StockTradeWacCalculator.Calculate([]));
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.StockTrades
            .AsNoTracking()
            .Include(t => t.FeeLines)
            .Where(t => t.UserId == userId);

        if (mineId.HasValue)
        {
            query = query.Where(t => t.MineId == mineId.Value);
        }
        else if (stockId.HasValue)
        {
            query = query.Where(t => t.StockId == stockId.Value);
        }

        var entities = await query
            .OrderByDescending(t => t.TradeDate)
            .ThenByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        var summaries = entities.Select(MapSummary).ToList();
        var wacSummary = StockTradeWacCalculator.Calculate(entities.Select(ToLedgerItem));
        return new StockTradeLedgerView(summaries, wacSummary);
    }

    private async Task<StockTradeEntity> BuildAndStageTradeAsync(
        ApplicationDbContext db,
        string userId,
        RecordStockTradeInput input,
        Guid? excludedTradeIdForPositionCheck,
        Guid? replacesTradeId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("A signed-in member is required to record a trade.", nameof(userId));
        }

        ArgumentNullException.ThrowIfNull(input);
        if (input.TradeDate == default)
        {
            throw new ArgumentException("Enter a valid trade date.", nameof(input));
        }

        if (input.Quantity <= 0m)
        {
            throw new ArgumentException("Quantity must be greater than zero.", nameof(input));
        }

        if (input.UnitPrice < 0m)
        {
            throw new ArgumentException("Unit price cannot be negative.", nameof(input));
        }

        if (input.StockId is null && input.MineId is null)
        {
            throw new ArgumentException("Link the trade to either a catalogue security or a member position.", nameof(input));
        }

        if (input.MineId is Guid mineId)
        {
            var manualPositionCurrency = await db.Mines
                .Where(m => m.Id == mineId && m.UserId == userId)
                .Select(m => m.Currency!.Code)
                .SingleOrDefaultAsync(cancellationToken);
            if (manualPositionCurrency is null)
            {
                throw new ArgumentException("The selected holding could not be found.", nameof(input));
            }

            if (input.StockId is null)
            {
                var requestedCurrencyCode = NormalizeCurrencyCode(input.NativeCurrencyCode);
                var positionCurrencyCode = NormalizeCurrencyCode(manualPositionCurrency);
                if (!string.Equals(requestedCurrencyCode, positionCurrencyCode, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        $"Trade currency ({requestedCurrencyCode}) must match the selected manual position's currency ({positionCurrencyCode}).",
                        nameof(input));
                }
            }
        }

        var scope = await ResolveSecurityScopeAsync(db, input.StockId, input.NativeCurrencyCode, cancellationToken);
        if (scope.IsBursaExchange && input.Quantity % 1m != 0m)
        {
            throw new ArgumentException("Bursa Malaysia securities require whole-share quantities.", nameof(input));
        }

        if (input.EntryType == StockTradeEntryType.Sell)
        {
            var existingQuery = db.StockTrades.AsNoTracking()
                .Where(t => t.UserId == userId
                    && t.Status == StockTradeStatus.Active
                    && t.TradeDate <= input.TradeDate);

            if (input.MineId.HasValue)
            {
                existingQuery = existingQuery.Where(t => t.MineId == input.MineId.Value);
            }
            else if (input.StockId.HasValue)
            {
                existingQuery = existingQuery.Where(t => t.StockId == input.StockId.Value);
            }

            if (excludedTradeIdForPositionCheck.HasValue)
            {
                existingQuery = existingQuery.Where(t => t.Id != excludedTradeIdForPositionCheck.Value);
            }

            var priorTrades = await existingQuery.ToListAsync(cancellationToken);
            var priorSummary = StockTradeWacCalculator.Calculate(priorTrades.Select(ToLedgerItem));
            if (priorSummary.SharesHeld < input.Quantity)
            {
                throw new ArgumentException(
                    $"Sell quantity ({input.Quantity:0.########}) exceeds active shares held ({priorSummary.SharesHeld:0.########}) as of {input.TradeDate:yyyy-MM-dd}.",
                    nameof(input));
            }
        }

        ResolvedTradeCostEstimate? resolvedEstimate = null;
        if (input.EntryType is StockTradeEntryType.Buy or StockTradeEntryType.Sell
            && input.FeeInput.Mode is TradeFeeEntryMode.Estimated or TradeFeeEntryMode.AdjustedLines)
        {
            var calcSide = input.EntryType == StockTradeEntryType.Sell ? TradeSide.Sell : TradeSide.Buy;
            var query = new TradeScheduleQuery(
                calcSide,
                decimal.Round(input.Quantity * input.UnitPrice, 4, MidpointRounding.AwayFromZero),
                input.Quantity,
                input.TradeDate,
                scope.CurrencyCode,
                scope.CountryId,
                scope.ExchangeId,
                scope.MarketId,
                input.SecurityType ?? scope.SecurityType,
                input.BrokerProfileCode,
                input.RouteCode);

            resolvedEstimate = await workflowService.EstimateAsync(query, cancellationToken);
            if (input.FeeInput.Mode == TradeFeeEntryMode.Estimated && !resolvedEstimate.HasConfiguredSchedule)
            {
                throw new ArgumentException(
                    "No Admin fee schedule is configured for this market and date. Enter your actual fee total or adjusted fee lines instead.",
                    nameof(input));
            }
        }

        var snapshot = TradeCostWorkflowService.MaterializeSnapshot(
            input.EntryType,
            input.Quantity,
            input.UnitPrice,
            scope.CurrencyCode,
            input.FeeInput,
            resolvedEstimate);

        var (fxTargetCurrency, appliedFxRate, fxRateDate, fxSourceKind, fxSourceRef, convertedNetAmount) =
            ResolveFxSnapshot(scope.CurrencyCode, snapshot.NetTradeAmount, input.TradeDate, input.FxSnapshot);

        var now = DateTimeOffset.UtcNow;
        var trade = new StockTradeEntity
        {
            UserId = userId,
            MineId = input.MineId,
            StockId = input.StockId,
            EntryType = input.EntryType,
            Status = StockTradeStatus.Active,
            TradeDate = input.TradeDate,
            Quantity = input.Quantity,
            UnitPrice = input.UnitPrice,
            NativeCurrencyCode = scope.CurrencyCode,
            GrossTradeAmount = snapshot.GrossTradeAmount,
            TotalFeeAmount = snapshot.TotalFeeAmount,
            NetTradeAmount = snapshot.NetTradeAmount,
            FeeEntryMode = snapshot.FeeEntryMode,
            AppliedBrokerProfileCode = snapshot.AppliedBrokerProfileCode ?? NormalizeOptionalText(input.BrokerProfileCode, 64, "Broker profile code"),
            AppliedBrokerProfileName = snapshot.AppliedBrokerProfileName ?? NormalizeOptionalText(input.BrokerProfileName, 150, "Broker profile name"),
            FxTargetCurrencyCode = fxTargetCurrency,
            AppliedFxRate = appliedFxRate,
            FxRateDate = fxRateDate,
            FxSourceKind = fxSourceKind,
            FxSourceReference = fxSourceRef,
            ConvertedNetAmount = convertedNetAmount,
            ReplacesTradeId = replacesTradeId,
            Notes = NormalizeOptionalText(input.Notes, 500, "Notes"),
            CreatedAt = now
        };

        foreach (var line in snapshot.FeeLines)
        {
            trade.FeeLines.Add(new StockTradeFeeLineEntity
            {
                UserId = userId,
                SortOrder = line.SortOrder,
                RuleCode = line.RuleCode,
                Label = line.Label,
                BasisCode = line.BasisCode,
                RateOrAmountSnapshot = line.RateOrAmountSnapshot,
                EstimatedAmount = line.EstimatedAmount,
                Amount = line.Amount,
                CurrencyCode = line.CurrencyCode,
                SourceKind = line.SourceKind,
                IsOverridden = line.IsOverridden,
                CopiedRuleSnapshotJson = line.CopiedRuleSnapshotJson,
                CreatedAt = now
            });
        }

        db.StockTrades.Add(trade);
        return trade;
    }

    private static async Task<SecurityScope> ResolveSecurityScopeAsync(
        ApplicationDbContext db,
        int? stockId,
        string? requestedCurrencyCode,
        CancellationToken cancellationToken)
    {
        if (!stockId.HasValue)
        {
            var manualCurrency = NormalizeCurrencyCode(requestedCurrencyCode);
            return new SecurityScope(manualCurrency, null, null, null, null, IsBursaExchange: false);
        }

        var stock = await db.Stocks.IgnoreQueryFilters()
            .Include(s => s.Market)
            .ThenInclude(m => m.Exchange)
            .Where(s => s.Id == stockId.Value && !s.IsDeleted)
            .Select(s => new
            {
                s.Currency,
                CountryId = (int?)s.Market.Exchange.CountryId,
                ExchangeId = (int?)s.Market.ExchangeId,
                MarketId = (int?)s.MarketId,
                s.SecurityType,
                s.Market.Exchange.ExchangeCode
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new ArgumentException("The selected stock could not be found.", nameof(stockId));

        var stockCurrency = NormalizeCurrencyCode(stock.Currency);
        if (!string.IsNullOrWhiteSpace(requestedCurrencyCode))
        {
            var requested = NormalizeCurrencyCode(requestedCurrencyCode);
            if (!string.Equals(requested, stockCurrency, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"Trade currency ({requested}) must match the selected security's listing currency ({stockCurrency}).",
                    nameof(requestedCurrencyCode));
            }
        }

        var isBursa = string.Equals(stock.ExchangeCode, "BURSA", StringComparison.OrdinalIgnoreCase);
        return new SecurityScope(
            stockCurrency,
            stock.CountryId,
            stock.ExchangeId,
            stock.MarketId,
            stock.SecurityType.ToString(),
            isBursa);
    }

    private static TradeScheduleQuery CreateScheduleQuery(StockTradeEstimateInput input, SecurityScope scope) =>
        new(
            input.Side,
            decimal.Round(input.Quantity * input.UnitPrice, 4, MidpointRounding.AwayFromZero),
            input.Quantity,
            input.TradeDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : input.TradeDate,
            scope.CurrencyCode,
            scope.CountryId,
            scope.ExchangeId,
            scope.MarketId,
            input.SecurityType ?? scope.SecurityType,
            input.BrokerProfileCode,
            input.RouteCode);

    private static (
        string? TargetCurrencyCode,
        decimal? AppliedFxRate,
        DateOnly? FxRateDate,
        TradeFxSourceKind? SourceKind,
        string? SourceReference,
        decimal? ConvertedNetAmount) ResolveFxSnapshot(
            string nativeCurrencyCode,
            decimal netTradeAmount,
            DateOnly tradeDate,
            StockTradeFxSnapshotInput? fxInput)
    {
        if (fxInput is null || string.IsNullOrWhiteSpace(fxInput.TargetCurrencyCode))
        {
            return (null, null, null, null, null, null);
        }

        var targetCurrency = NormalizeCurrencyCode(fxInput.TargetCurrencyCode);
        var sourceRef = NormalizeOptionalText(fxInput.SourceReference, 200, "FX source reference");

        if (string.Equals(targetCurrency, nativeCurrencyCode, StringComparison.OrdinalIgnoreCase))
        {
            return (
                targetCurrency,
                1.00000000m,
                fxInput.RateDate ?? tradeDate,
                TradeFxSourceKind.SameCurrency,
                sourceRef,
                netTradeAmount);
        }

        if (fxInput.AppliedRate is not { } rate)
        {
            return (
                targetCurrency,
                null,
                fxInput.RateDate,
                TradeFxSourceKind.Unavailable,
                sourceRef,
                null);
        }

        if (rate <= 0m)
        {
            throw new ArgumentException("Applied FX rate must be greater than zero.", nameof(fxInput));
        }

        var sourceKind = fxInput.SourceKind is null or TradeFxSourceKind.SameCurrency or TradeFxSourceKind.Unavailable
            ? TradeFxSourceKind.ManualEntry
            : fxInput.SourceKind.Value;

        var converted = decimal.Round(netTradeAmount * rate, 4, MidpointRounding.AwayFromZero);
        return (
            targetCurrency,
            rate,
            fxInput.RateDate ?? tradeDate,
            sourceKind,
            sourceRef,
            converted);
    }

    private static async Task<StockTradePositionSummary> CalculateSummaryInternalAsync(
        ApplicationDbContext db,
        string userId,
        int? stockId,
        Guid? mineId,
        CancellationToken cancellationToken)
    {
        var query = db.StockTrades.AsNoTracking().Where(t => t.UserId == userId);
        if (mineId.HasValue)
        {
            query = query.Where(t => t.MineId == mineId.Value);
        }
        else if (stockId.HasValue)
        {
            query = query.Where(t => t.StockId == stockId.Value);
        }

        var items = await query
            .Select(t => new StockTradeLedgerItem(
                t.Id,
                t.EntryType,
                t.Status,
                t.TradeDate,
                t.Quantity,
                t.GrossTradeAmount,
                t.TotalFeeAmount,
                t.CreatedAt))
            .ToListAsync(cancellationToken);

        return StockTradeWacCalculator.Calculate(items);
    }

    private static StockTradeLedgerItem ToLedgerItem(StockTradeEntity entity) =>
        new(
            entity.Id,
            entity.EntryType,
            entity.Status,
            entity.TradeDate,
            entity.Quantity,
            entity.GrossTradeAmount,
            entity.TotalFeeAmount,
            entity.CreatedAt);

    private static StockTradeSummary MapSummary(StockTradeEntity entity) =>
        new(
            entity.Id,
            entity.MineId,
            entity.StockId,
            entity.EntryType,
            entity.Status,
            entity.TradeDate,
            entity.Quantity,
            entity.UnitPrice,
            entity.NativeCurrencyCode,
            entity.GrossTradeAmount,
            entity.TotalFeeAmount,
            entity.NetTradeAmount,
            entity.FeeEntryMode,
            entity.AppliedBrokerProfileCode,
            entity.AppliedBrokerProfileName,
            entity.FxTargetCurrencyCode,
            entity.AppliedFxRate,
            entity.FxRateDate,
            entity.FxSourceKind,
            entity.FxSourceReference,
            entity.ConvertedNetAmount,
            entity.ReplacesTradeId,
            entity.VoidedAt,
            entity.VoidReason,
            entity.Notes,
            [
                .. entity.FeeLines
                    .OrderBy(l => l.SortOrder)
                    .Select(l => new StockTradeFeeLineSummary(
                        l.Id,
                        l.SortOrder,
                        l.RuleCode,
                        l.Label,
                        l.BasisCode,
                        l.RateOrAmountSnapshot,
                        l.EstimatedAmount,
                        l.Amount,
                        l.CurrencyCode,
                        l.SourceKind,
                        l.IsOverridden))
            ]);

    private static string NormalizeCurrencyCode(string? value)
    {
        var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized.Length != 3)
        {
            throw new ArgumentException("Select a valid three-letter currency code.", nameof(value));
        }

        return normalized;
    }

    private static string? NormalizeOptionalText(string? value, int maxLength, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"{fieldName} cannot exceed {maxLength} characters.", nameof(value));
        }

        return trimmed;
    }

    private sealed record SecurityScope(
        string CurrencyCode,
        int? CountryId,
        int? ExchangeId,
        int? MarketId,
        string? SecurityType,
        bool IsBursaExchange);
}
