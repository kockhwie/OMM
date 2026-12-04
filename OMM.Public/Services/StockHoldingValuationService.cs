using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Public.Models;

namespace OMM.Public.Services;

public sealed record StockHoldingValuationSummary(
    Guid Id,
    StockHoldingValuationAction Action,
    DateOnly ValuationDate,
    decimal? PricePerShare,
    string NativeCurrencyCode,
    string? SourceReference,
    Guid? ReplacesValuationId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? VoidedAt,
    string? VoidReason);

public sealed record ResolvedStockHoldingValuation(
    decimal? PricePerShare,
    DateOnly ValuationDate,
    string? SourceReference,
    StockHoldingValuationAction Action);

public sealed class StockHoldingValuationService(IDbContextFactory<ApplicationDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<StockHoldingValuationSummary>> GetHistoryAsync(
        string userId,
        Guid mineId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entries = await db.StockHoldingValuations.AsNoTracking()
            .Where(item => item.UserId == userId && item.MineId == mineId)
            .OrderByDescending(item => item.ValuationDate)
            .ThenByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);

        return [.. entries.Select(Map)];
    }

    public async Task<ResolvedStockHoldingValuation?> ResolveAsync(
        string userId,
        Guid mineId,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var latest = await db.StockHoldingValuations.AsNoTracking()
            .Where(item => item.UserId == userId
                && item.MineId == mineId
                && item.ValuationDate <= asOfDate
                && !item.VoidedAt.HasValue)
            .OrderByDescending(item => item.ValuationDate)
            .ThenByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (latest is null)
        {
            return null;
        }

        return new ResolvedStockHoldingValuation(
            latest.Action == StockHoldingValuationAction.PriceOverride ? latest.PricePerShare : null,
            latest.ValuationDate,
            latest.SourceReference,
            latest.Action);
    }

    public async Task<IReadOnlyDictionary<Guid, ResolvedStockHoldingValuation>> ResolveManyAsync(
        string userId,
        IReadOnlyCollection<Guid> mineIds,
        DateOnly asOfDate,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        if (mineIds.Count == 0)
        {
            return new Dictionary<Guid, ResolvedStockHoldingValuation>();
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entries = await db.StockHoldingValuations.AsNoTracking()
            .Where(item => item.UserId == userId
                && mineIds.Contains(item.MineId)
                && item.ValuationDate <= asOfDate
                && !item.VoidedAt.HasValue)
            .OrderByDescending(item => item.ValuationDate)
            .ThenByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .ToListAsync(cancellationToken);

        return entries
            .GroupBy(item => item.MineId)
            .ToDictionary(
                group => group.Key,
                group =>
                {
                    var latest = group.First();
                    return new ResolvedStockHoldingValuation(
                        latest.Action == StockHoldingValuationAction.PriceOverride ? latest.PricePerShare : null,
                        latest.ValuationDate,
                        latest.SourceReference,
                        latest.Action);
                });
    }

    public Task<StockHoldingValuationSummary> AddOverrideAsync(
        string userId,
        Guid mineId,
        DateOnly valuationDate,
        decimal pricePerShare,
        string? sourceReference,
        CancellationToken cancellationToken = default) =>
        SaveEntryAsync(
            userId,
            mineId,
            valuationDate,
            StockHoldingValuationAction.PriceOverride,
            pricePerShare,
            sourceReference,
            null,
            cancellationToken);

    public Task<StockHoldingValuationSummary> ResetToSharedReferenceAsync(
        string userId,
        Guid mineId,
        DateOnly valuationDate,
        CancellationToken cancellationToken = default) =>
        SaveEntryAsync(
            userId,
            mineId,
            valuationDate,
            StockHoldingValuationAction.ResetToSharedReference,
            null,
            "Reset to shared reference",
            null,
            cancellationToken);

    public async Task<StockHoldingValuationSummary> ReplaceOverrideAsync(
        string userId,
        Guid valuationId,
        DateOnly valuationDate,
        decimal pricePerShare,
        string? sourceReference,
        string? voidReason,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        ValidatePrice(valuationDate, pricePerShare);
        var normalizedSource = NormalizeSource(sourceReference);
        var normalizedReason = NormalizeVoidReason(voidReason);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.StockHoldingValuations.SingleOrDefaultAsync(
            item => item.Id == valuationId && item.UserId == userId,
            cancellationToken)
            ?? throw new KeyNotFoundException("The valuation record could not be found.");
        if (existing.Action != StockHoldingValuationAction.PriceOverride || existing.VoidedAt.HasValue)
        {
            throw new InvalidOperationException("Only an active manual price override can be corrected.");
        }

        await ValidateHoldingAsync(db, userId, existing.MineId, existing.NativeCurrencyCode, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        existing.VoidedAt = now;
        existing.VoidReason = normalizedReason ?? "Replaced by a corrected valuation";
        existing.ModifiedAt = now;

        var replacement = CreateEntry(
            userId,
            existing.MineId,
            valuationDate,
            StockHoldingValuationAction.PriceOverride,
            pricePerShare,
            existing.NativeCurrencyCode,
            normalizedSource,
            existing.Id,
            now);
        db.StockHoldingValuations.Add(replacement);
        await db.SaveChangesAsync(cancellationToken);
        return Map(replacement);
    }

    public async Task<bool> VoidAsync(
        string userId,
        Guid valuationId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);
        var normalizedReason = NormalizeVoidReason(reason);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await db.StockHoldingValuations.SingleOrDefaultAsync(
            item => item.Id == valuationId && item.UserId == userId,
            cancellationToken);
        if (entry is null || entry.VoidedAt.HasValue)
        {
            return false;
        }

        entry.VoidedAt = DateTimeOffset.UtcNow;
        entry.VoidReason = normalizedReason;
        entry.ModifiedAt = entry.VoidedAt;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<StockHoldingValuationSummary> SaveEntryAsync(
        string userId,
        Guid mineId,
        DateOnly valuationDate,
        StockHoldingValuationAction action,
        decimal? pricePerShare,
        string? sourceReference,
        Guid? replacesValuationId,
        CancellationToken cancellationToken)
    {
        ValidateUserId(userId);
        if (action == StockHoldingValuationAction.PriceOverride)
        {
            ValidatePrice(valuationDate, pricePerShare ?? throw new ArgumentException("Enter a positive price per share.", nameof(pricePerShare)));
        }
        else if (valuationDate == default || valuationDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new ArgumentOutOfRangeException(nameof(valuationDate), "Choose a valid valuation date no later than today.");
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var currencyCode = await ValidateHoldingAsync(db, userId, mineId, expectedCurrencyCode: null, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var entry = CreateEntry(
            userId,
            mineId,
            valuationDate,
            action,
            pricePerShare,
            currencyCode,
            action == StockHoldingValuationAction.ResetToSharedReference ? "Reset to shared reference" : NormalizeSource(sourceReference),
            replacesValuationId,
            now);
        db.StockHoldingValuations.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        return Map(entry);
    }

    private static async Task<string> ValidateHoldingAsync(
        ApplicationDbContext db,
        string userId,
        Guid mineId,
        string? expectedCurrencyCode,
        CancellationToken cancellationToken)
    {
        var mine = await db.Mines
            .Include(item => item.Currency)
            .Include(item => item.Positions)
            .SingleOrDefaultAsync(item => item.Id == mineId && item.UserId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("The stock holding could not be found.");

        if (mine.Type is not (MineType.Stocks or MineType.StocksUs or MineType.Reit or MineType.Etf))
        {
            throw new InvalidOperationException("Dated stock valuations are available only for stock, REIT, and ETF holdings.");
        }

        var stockIds = mine.Positions
            .Where(position => position.UserId == userId && position.StockId.HasValue)
            .Select(position => position.StockId!.Value)
            .Distinct()
            .ToArray();
        if (stockIds.Length > 1)
        {
            throw new InvalidOperationException("This holding is linked to more than one catalogue security and cannot use a single per-share valuation.");
        }

        var currencyCode = mine.Currency?.Code
            ?? throw new InvalidOperationException("The holding has no currency configured.");
        var stockCurrency = stockIds.Length == 0
            ? currencyCode
            : await db.Stocks
                .Where(stock => stock.Id == stockIds[0])
                .Select(stock => stock.Currency)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("The linked catalogue security could not be found.");
        if (!string.Equals(currencyCode, stockCurrency, StringComparison.OrdinalIgnoreCase)
            || (expectedCurrencyCode is not null && !string.Equals(expectedCurrencyCode, stockCurrency, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("The holding currency no longer matches the security's listing currency.");
        }

        return stockCurrency;
    }

    private static StockHoldingValuationEntity CreateEntry(
        string userId,
        Guid mineId,
        DateOnly valuationDate,
        StockHoldingValuationAction action,
        decimal? pricePerShare,
        string currencyCode,
        string? sourceReference,
        Guid? replacesValuationId,
        DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        MineId = mineId,
        Action = action,
        ValuationDate = valuationDate,
        PricePerShare = pricePerShare,
        NativeCurrencyCode = currencyCode,
        SourceReference = sourceReference,
        ReplacesValuationId = replacesValuationId,
        CreatedAt = now,
        IsDeleted = false
    };

    private static StockHoldingValuationSummary Map(StockHoldingValuationEntity entry) => new(
        entry.Id,
        entry.Action,
        entry.ValuationDate,
        entry.PricePerShare,
        entry.NativeCurrencyCode,
        entry.SourceReference,
        entry.ReplacesValuationId,
        entry.CreatedAt,
        entry.VoidedAt,
        entry.VoidReason);

    private static void ValidatePrice(DateOnly valuationDate, decimal pricePerShare)
    {
        if (valuationDate == default || valuationDate > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            throw new ArgumentOutOfRangeException(nameof(valuationDate), "Choose a valid valuation date no later than today.");
        }
        if (pricePerShare <= 0m || pricePerShare > 999999999999.999999m || decimal.Round(pricePerShare, 6) != pricePerShare)
        {
            throw new ArgumentOutOfRangeException(nameof(pricePerShare), "Enter a positive price with no more than 12 integer digits and 6 decimal places.");
        }
    }

    private static string NormalizeSource(string? sourceReference)
    {
        var normalized = sourceReference?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return "Member-entered";
        }
        if (normalized.Length > 300)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceReference), "Price source must be 300 characters or fewer.");
        }
        return normalized;
    }

    private static string? NormalizeVoidReason(string? reason)
    {
        var normalized = reason?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return null;
        }
        if (normalized.Length > 300)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), "Void reason must be 300 characters or fewer.");
        }
        return normalized;
    }

    private static void ValidateUserId(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("A signed-in member is required to manage a stock valuation.", nameof(userId));
        }
    }
}
