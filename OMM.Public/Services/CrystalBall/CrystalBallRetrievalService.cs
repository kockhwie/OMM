using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Public.Models;
using OMM.Public.Services;
using OMM.Shared.CrystalBall;

namespace OMM.Public.Services.CrystalBall;

/// <summary>
/// Retrieves authoritative OMM master data (sectors, subsectors, stock mappings, historical events)
/// and a privacy-minimised, member-scoped portfolio snapshot from PostgreSQL.
/// </summary>
public sealed class CrystalBallRetrievalService(
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IOptions<CrystalBallQuotaOptions> quotaOptions,
    ILogger<CrystalBallRetrievalService> logger,
    ICrystalBallCache cache) : ICrystalBallRetrievalService
{
    private sealed record IncomeResilienceRecord(
        decimal Amount,
        RecordFrequency Frequency,
        IncomeClass Classification,
        string? CurrencyCode);

    private sealed record DebtResilienceRecord(
        decimal Balance,
        decimal MonthlyPayment,
        string? CurrencyCode);

    private sealed record CashHoldingResilienceRecord(decimal CurrentValue, string? CurrencyCode);

    private sealed record ExpenseResilienceRecord(
        decimal Amount,
        RecordFrequency Frequency,
        string? CurrencyCode);

    private sealed record PropertyMortgageRecord(
        Guid Id,
        Guid? LinkedMineId,
        decimal Balance,
        decimal MonthlyPayment,
        string? CurrencyCode);

    private static readonly TimeSpan TaxonomyCacheLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan StockMapCacheLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan HistoricalReferenceCacheLifetime = TimeSpan.FromMinutes(10);

    public async Task<CrystalBallRetrievalResult> RetrieveAsync(
        CrystalBallRetrievalRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var taxonomyKey = JsonSerializer.Serialize(new { request.SectorTaxonomyVersion });
        if (!cache.TryGet<IReadOnlyList<SectorTaxonomyItem>>("sector-taxonomy", taxonomyKey, out var sectors) || sectors is null)
        {
            sectors = await LoadSectorTaxonomyAsync(db, cancellationToken);
            cache.Set("sector-taxonomy", taxonomyKey, sectors, TaxonomyCacheLifetime);
        }

        var maxMentionedTerms = Math.Clamp(quotaOptions.Value.MaxMentionedStockTerms, 1, 100);
        var maxStockMatches = Math.Clamp(quotaOptions.Value.MaxStockMatches, 1, 500);
        var stockTerms = GetMentionedStockTerms(request.Call1, maxMentionedTerms);
        var stocksKey = JsonSerializer.Serialize(new { stockTerms, maxStockMatches });
        IReadOnlyList<StockMappingItem> matchedStocks;
        if (stockTerms.Count == 0)
        {
            matchedStocks = [];
        }
        else if (!cache.TryGet<IReadOnlyList<StockMappingItem>>("stock-mappings", stocksKey, out var cachedStocks) || cachedStocks is null)
        {
            matchedStocks = await LoadMentionedStocksAsync(db, stockTerms, maxStockMatches, cancellationToken);
            cache.Set("stock-mappings", stocksKey, matchedStocks, StockMapCacheLifetime);
        }
        else
        {
            matchedStocks = cachedStocks;
        }

        var maxHistoricalReferences = Math.Clamp(quotaOptions.Value.MaxHistoricalEventReferences, 1, 100);
        var historicalReferences = GetHistoricalReferences(request.Call1, maxHistoricalReferences);
        var historyKey = JsonSerializer.Serialize(new { historicalReferences });
        IReadOnlyList<HistoricalEventMatch> historicalEvents;
        if (historicalReferences.Count == 0)
        {
            historicalEvents = [];
        }
        else if (!cache.TryGet<IReadOnlyList<HistoricalEventMatch>>("historical-references", historyKey, out var cachedEvents) || cachedEvents is null)
        {
            historicalEvents = await ResolveHistoricalEventsAsync(db, historicalReferences, cancellationToken);
            cache.Set("historical-references", historyKey, historicalEvents, HistoricalReferenceCacheLifetime);
        }
        else
        {
            historicalEvents = cachedEvents;
        }

        CrystalBallPortfolioSnapshot? portfolioSnapshot = null;
        if (request.PortfolioOptIn &&
            request.MemberAiProcessingConsent &&
            !string.IsNullOrWhiteSpace(request.MemberId))
        {
            portfolioSnapshot = await LoadMinimisedPortfolioAsync(
                db,
                request.MemberId,
                Math.Clamp(quotaOptions.Value.MaxPortfolioHoldings, 1, 1_000),
                cancellationToken);
        }

        var coverage = DetermineCoverageStatus(request, portfolioSnapshot);

        if (logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug(
                "Crystal Ball retrieval complete for member {MemberId}: {SectorCount} sectors, {StockCount} stocks, {HoldingCount} holdings, coverage={Coverage}.",
                request.MemberId, sectors.Count, matchedStocks.Count, portfolioSnapshot?.Holdings.Count ?? 0, coverage);
        }

        return new CrystalBallRetrievalResult(
            SectorTaxonomyVersion: request.SectorTaxonomyVersion,
            Sectors: sectors,
            MatchedStocks: matchedStocks,
            HistoricalEvents: historicalEvents,
            PortfolioSnapshot: portfolioSnapshot,
            DataCoverageStatus: coverage);
    }

    private static async Task<IReadOnlyList<SectorTaxonomyItem>> LoadSectorTaxonomyAsync(
        ApplicationDbContext db,
        CancellationToken ct)
    {
        var sectorRows = await db.Sectors
            .AsNoTracking()
            .Where(s => s.IsActive)
            .Include(s => s.Country)
            .Include(s => s.SubSectors.Where(ss => ss.IsActive))
            .OrderBy(s => s.Id)
            .ToListAsync(ct);

        return [.. sectorRows.Select(s => new SectorTaxonomyItem(
                s.Id,
                s.SectorCode,
                s.SectorName_EN,
                s.Country?.CountryCode ?? "MY",
                [.. s.SubSectors
                    .OrderBy(ss => ss.Id)
                    .Select(ss => new SubSectorTaxonomyItem(ss.Id, ss.SubSectorCode, ss.SubSectorName_EN))]))];
    }

    private static async Task<IReadOnlyList<StockMappingItem>> LoadMentionedStocksAsync(
        ApplicationDbContext db,
        IReadOnlyList<string> terms,
        int maxMatches,
        CancellationToken ct)
    {
        var upperTerms = terms.Select(t => t.ToUpperInvariant()).ToList();

        var stocks = await db.Stocks
            .AsNoTracking()
            .Where(s => s.IsActive &&
                (upperTerms.Contains(s.StockCode.ToUpper()) ||
                 terms.Any(t => EF.Functions.ILike(s.ShortName_EN, t))))
            .Include(s => s.Market)
                .ThenInclude(m => m.Exchange)
                    .ThenInclude(e => e.Country)
            .Include(s => s.SubSector)
            .OrderBy(s => s.StockCode)
            .ThenBy(s => s.Id)
            .Take(maxMatches)
            .ToListAsync(ct);

        var exposureMappings = await LoadCompanyExposureMappingsAsync(
            db,
            [.. stocks.Select(s => s.Id)],
            ct);

        return [.. stocks.Select(s => new StockMappingItem(
            s.Id,
            s.StockCode,
            s.ShortName_EN,
            s.Market?.MarketCode ?? "MAIN",
            s.Market?.Exchange?.Country?.CountryCode ?? "MY",
            s.Currency,
            s.SectorId,
            s.SubSectorId,
            s.SubSector?.SubSectorCode,
            exposureMappings.GetValueOrDefault(s.Id, [])))];
    }

    private static async Task<Dictionary<int, IReadOnlyList<CompanyExposureMappingItem>>> LoadCompanyExposureMappingsAsync(
        ApplicationDbContext db,
        List<int> stockIds,
        CancellationToken ct)
    {
        if (stockIds.Count == 0)
        {
            return [];
        }

        var mappings = await db.CrystalBallStockSectorMappings
            .AsNoTracking()
            .Where(mapping => mapping.IsActive && stockIds.Contains(mapping.StockId))
            .OrderByDescending(mapping => mapping.RelevanceScore)
            .ThenBy(mapping => mapping.ScenarioTheme)
            .Select(mapping => new
            {
                mapping.StockId,
                Item = new CompanyExposureMappingItem(
                    mapping.ScenarioTheme,
                    mapping.SectorId,
                    mapping.SubSectorId,
                    mapping.SubSector == null ? null : mapping.SubSector.SubSectorCode,
                    mapping.RelevanceScore)
            })
            .ToListAsync(ct);

        return mappings
            .GroupBy(mapping => mapping.StockId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<CompanyExposureMappingItem>)[.. group.Select(mapping => mapping.Item)]);
    }

    private static async Task<List<HistoricalEventMatch>> ResolveHistoricalEventsAsync(
        ApplicationDbContext db,
        List<string> refs,
        CancellationToken ct)
    {
        var activeEvents = await db.CrystalBallHistoricalEvents
            .AsNoTracking()
            .Where(e => e.IsActive)
            .ToListAsync(ct);

        var results = new List<HistoricalEventMatch>(refs.Count);
        foreach (var rawRef in refs)
        {
            var match = activeEvents.FirstOrDefault(e =>
                string.Equals(e.ReferenceKey, rawRef, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.EventName, rawRef, StringComparison.OrdinalIgnoreCase));

            results.Add(match is not null
                ? new HistoricalEventMatch(match.HistoricalEventId, match.ReferenceKey, match.EventName, match.EventType, match.Description, IsVerified: true)
                : new HistoricalEventMatch(null, rawRef, rawRef, null, null, IsVerified: false));
        }

        return results;
    }

    private static List<string> GetMentionedStockTerms(Call1Output call1, int maximum) =>
        [.. call1.Entities.Tickers
            .Concat(call1.Entities.Companies)
            .Where(term => !string.IsNullOrWhiteSpace(term))
            .Select(term => term.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maximum)];

    private static List<string> GetHistoricalReferences(Call1Output call1, int maximum) =>
        [.. call1.TimeFraming.HistoricalReferences
            .Where(reference => !string.IsNullOrWhiteSpace(reference))
            .Select(reference => reference.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maximum)];

    private async Task<CrystalBallPortfolioSnapshot> LoadMinimisedPortfolioAsync(
        ApplicationDbContext db,
        string memberId,
        int maxHoldings,
        CancellationToken ct)
    {
        var totalValue = await db.Mines
            .AsNoTracking()
            .Where(m => m.UserId == memberId && m.CurrentValue > 0)
            .SumAsync(m => m.CurrentValue, ct);

        var mines = await db.Mines
            .AsNoTracking()
            .Where(m => m.UserId == memberId &&
                (m.CurrentValue > 0 || m.Category == MineCategory.Property))
            .OrderByDescending(m => m.CurrentValue)
            .ThenBy(m => m.Id)
            .Take(maxHoldings)
            .Include(m => m.Currency)
            .Include(m => m.Positions
                .Where(position => position.StockId.HasValue)
                .OrderBy(position => position.Id)
                .Take(1))
            .ToListAsync(ct);

        var stockIds = mines
            .SelectMany(m => m.Positions)
            .Where(p => p.StockId.HasValue)
            .Select(p => p.StockId!.Value)
            .Distinct()
            .ToList();

        var propertyMineIds = mines
            .Where(m => m.Category == MineCategory.Property)
            .Select(m => m.Id)
            .ToList();
        var linkedMortgageIds = mines
            .Where(m => m.Category == MineCategory.Property && m.LinkedBurdenId.HasValue)
            .Select(m => m.LinkedBurdenId!.Value)
            .Distinct()
            .ToList();
        var propertyMortgages = await LoadPropertyMortgagesAsync(
            db, memberId, propertyMineIds, linkedMortgageIds, ct);

        var stockLookup = stockIds.Count == 0
            ? []
            : (await db.Stocks
                .AsNoTracking()
                .Where(s => stockIds.Contains(s.Id))
                .Include(s => s.Market)
                    .ThenInclude(m => m.Exchange)
                        .ThenInclude(e => e.Country)
                .Include(s => s.SubSector)
                .ToListAsync(ct))
                .ToDictionary(
                    s => s.Id,
                    s => (
                        s.StockCode,
                        MarketCode: s.Market?.MarketCode ?? "MAIN",
                        CountryCode: s.Market?.Exchange?.Country?.CountryCode ?? "MY",
                        s.SectorId,
                        s.SubSectorId,
                         s.SubSector?.SubSectorCode));

        var exposureLookup = await LoadCompanyExposureMappingsAsync(db, stockIds, ct);
        var financialResilience = await LoadFinancialResilienceAsync(db, memberId, ct);

        var holdings = new List<MinimisedHoldingContext>();

        foreach (var mine in mines)
        {
            var currency = mine.Currency?.Code ?? "MYR";
            var weightPct = totalValue > 0 ? Math.Round(mine.CurrentValue / totalValue * 100m, 4) : 0m;
            var weightBand = ToWeightBand(weightPct);
            var firstStockPos = mine.Positions.FirstOrDefault(p => p.StockId.HasValue);

            int? sectorId = null;
            int? subSectorId = null;
            string? subSectorCode = null;
            string? ticker = null;
            string? marketCode = null;
            IReadOnlyList<CompanyExposureMappingItem> companyExposures = [];
            Guid? realPositionId = firstStockPos?.Id;

            if (firstStockPos?.StockId is int sid && stockLookup.TryGetValue(sid, out var stockInfo))
            {
                sectorId = stockInfo.SectorId;
                subSectorId = stockInfo.SubSectorId;
                subSectorCode = stockInfo.SubSectorCode;
                ticker = stockInfo.StockCode;
                marketCode = stockInfo.MarketCode;
                companyExposures = exposureLookup.GetValueOrDefault(sid, []);
            }

            var idType = MapAssetIdentifierType(mine.Category, mine.Type, marketCode);
            var completeness = sectorId.HasValue ? "COMPLETE" : "PARTIAL_UNMAPPED_SECTOR";
            var token = $"h_{holdings.Count + 1}";
            var propertyExposure = mine.Category == MineCategory.Property
                ? BuildPropertyExposure(mine, DeserializePropertyMetadata(mine), propertyMortgages)
                : null;

            holdings.Add(new MinimisedHoldingContext(
                HoldingToken: token,
                AssetIdentifierType: idType,
                AssetType: mine.Type.ToString(),
                DisplayLabel: mine.Name,
                TickerOrCode: ticker,
                MarketCode: marketCode,
                Currency: currency,
                WeightBand: weightBand,
                OmmSectorId: sectorId,
                OmmSubsectorId: subSectorId,
                SubsectorCode: subSectorCode,
                DataCompleteness: completeness,
                RealMineId: mine.Id,
                RealPositionId: realPositionId,
                ExactValue: mine.CurrentValue,
                ExactWeightPct: weightPct,
                ExposureMappings: companyExposures)
            {
                PropertyExposure = propertyExposure
            });
        }

        return new CrystalBallPortfolioSnapshot(
            SnapshotId: Guid.NewGuid(),
            CapturedAt: DateTimeOffset.UtcNow,
            TotalInvestableValue: totalValue,
            AssetBand: ToMyrAssetBand(totalValue),
            DenominatorBasis: "TOTAL_POSITIVE_MINES",
            Holdings: holdings)
        {
            FinancialResilience = financialResilience
        };
    }

    private MineMetadata? DeserializePropertyMetadata(MineEntity mine)
    {
        if (string.IsNullOrWhiteSpace(mine.MetadataJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<MineMetadata>(mine.MetadataJson);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception,
                "Could not parse metadata for a member property while building Crystal Ball context; property details will be marked unknown.");
            return null;
        }
    }

    private static async Task<List<PropertyMortgageRecord>> LoadPropertyMortgagesAsync(
        ApplicationDbContext db,
        string memberId,
        List<Guid> propertyMineIds,
        List<Guid> linkedMortgageIds,
        CancellationToken ct)
    {
        if (propertyMineIds.Count == 0 && linkedMortgageIds.Count == 0)
        {
            return [];
        }

        return await db.Burdens
            .AsNoTracking()
            .Where(b => b.UserId == memberId &&
                b.Type == BurdenType.Mortgage &&
                ((b.LinkedMineId.HasValue && propertyMineIds.Contains(b.LinkedMineId.Value)) ||
                 linkedMortgageIds.Contains(b.Id)))
            .Select(b => new PropertyMortgageRecord(
                b.Id,
                b.LinkedMineId,
                b.Balance,
                b.MonthlyPayment,
                b.Currency == null ? null : b.Currency.Code))
            .ToListAsync(ct);
    }

    private static MinimisedPropertyExposureContext BuildPropertyExposure(
        MineEntity mine,
        MineMetadata? metadata,
        IReadOnlyList<PropertyMortgageRecord> propertyMortgages)
    {
        var mortgages = propertyMortgages
            .Where(mortgage => mortgage.LinkedMineId == mine.Id ||
                (mortgage.Id == mine.LinkedBurdenId && mortgage.LinkedMineId is null))
            .ToList();
        var mortgageStatus = mortgages.Count > 0
            ? "MORTGAGE_RECORDED"
            : mine.LinkedBurdenId.HasValue ? "UNKNOWN" : "NO_MORTGAGE_LINKED";
        var mortgageAmountsKnown = mortgages.Count > 0 &&
            mortgages.All(mortgage => IsMyr(mortgage.CurrencyCode) &&
                mortgage.Balance >= 0m && mortgage.MonthlyPayment >= 0m);
        var rentalIncomeBand = GetPropertyRentalIncomeBand(mine, metadata);

        return new MinimisedPropertyExposureContext(
            PropertyType: ToPropertyTypeBand(metadata?.PropertyType, mine.Type),
            ValuationBand: ToPropertyValuationBand(mine.CurrentValue, mine.Currency?.Code),
            OwnershipBand: ToOwnershipBand(metadata?.OwnershipPct),
            RentalIncomeBand: rentalIncomeBand,
            MortgageStatus: mortgageStatus,
            MortgageBalanceBand: mortgageStatus == "NO_MORTGAGE_LINKED"
                ? "NOT_LINKED"
                : mortgageAmountsKnown
                    ? ToMortgageBalanceBand(mortgages.Sum(mortgage => mortgage.Balance))
                    : "UNKNOWN",
            MortgagePaymentBand: mortgageStatus == "NO_MORTGAGE_LINKED"
                ? "NOT_LINKED"
                : mortgageAmountsKnown
                    ? ToMortgagePaymentBand(mortgages.Sum(mortgage => mortgage.MonthlyPayment))
                    : "UNKNOWN");
    }

    private static string GetPropertyRentalIncomeBand(MineEntity mine, MineMetadata? metadata)
    {
        if (!IsMyr(mine.Currency?.Code))
        {
            return "UNKNOWN";
        }

        decimal? netRentalIncome;
        if (metadata?.RentalIncomeMonthly is decimal grossRentalIncome)
        {
            var maintenanceCost = metadata.MaintenanceCostMonthly ?? 0m;
            if (grossRentalIncome < 0m || maintenanceCost < 0m)
            {
                return "UNKNOWN";
            }

            netRentalIncome = Math.Max(0m, grossRentalIncome - maintenanceCost);
        }
        else
        {
            netRentalIncome = mine.MonthlyIncome > 0m ? mine.MonthlyIncome : null;
        }

        if (netRentalIncome is null)
        {
            return "NOT_RECORDED";
        }

        return netRentalIncome.Value switch
        {
            <= 0m => "NO_NET_RENTAL_RECORDED",
            < 1_000m => "UNDER_RM1K",
            < 3_000m => "RM1K_TO_RM3K",
            < 5_000m => "RM3K_TO_RM5K",
            _ => "OVER_RM5K"
        };
    }

    private static string ToPropertyValuationBand(decimal value, string? currencyCode)
    {
        if (!IsMyr(currencyCode))
        {
            return "UNKNOWN";
        }

        return value switch
        {
            <= 0m => "NOT_RECORDED",
            < 100_000m => "UNDER_RM100K",
            < 300_000m => "RM100K_TO_RM300K",
            < 600_000m => "RM300K_TO_RM600K",
            < 1_000_000m => "RM600K_TO_RM1M",
            _ => "OVER_RM1M"
        };
    }

    private static string ToOwnershipBand(decimal? ownershipPct) => ownershipPct switch
    {
        > 0m and <= 25m => "UP_TO_25_PCT",
        > 25m and <= 50m => "OVER_25_TO_50_PCT",
        > 50m and <= 75m => "OVER_50_TO_75_PCT",
        > 75m and <= 100m => "OVER_75_TO_100_PCT",
        _ => "UNKNOWN"
    };

    private static string ToPropertyTypeBand(string? propertyType, MineType mineType)
    {
        if (string.IsNullOrWhiteSpace(propertyType))
        {
            return mineType switch
            {
                MineType.PropertyResidential => "RESIDENTIAL_PROPERTY",
                MineType.PropertyCommercial => "COMMERCIAL_PROPERTY",
                _ => "UNKNOWN"
            };
        }

        return propertyType.Trim().ToUpperInvariant() switch
        {
            "CONDOMINIUM" or "CONDO" or "APARTMENT" or "SERVICED APT" => "CONDOMINIUM",
            "TERRACED HOUSE" or "TERRACED" => "TERRACED_HOUSE",
            "SEMI-D" or "SEMI-DETACHED" => "SEMI_DETACHED",
            "BUNGALOW" => "BUNGALOW",
            "COMMERCIAL SHOP" or "COMMERCIAL SHOPLOT" or "OFFICE" => "COMMERCIAL_PROPERTY",
            "LAND" or "AGRICULTURAL LAND" => "LAND",
            _ => "UNKNOWN"
        };
    }

    private static string ToMortgageBalanceBand(decimal balance) => balance switch
    {
        <= 0m => "NO_OUTSTANDING_BALANCE_RECORDED",
        < 100_000m => "UNDER_RM100K",
        < 300_000m => "RM100K_TO_RM300K",
        < 600_000m => "RM300K_TO_RM600K",
        _ => "OVER_RM600K"
    };

    private static string ToMortgagePaymentBand(decimal monthlyPayment) => monthlyPayment switch
    {
        <= 0m => "NO_PAYMENT_RECORDED",
        < 1_000m => "UNDER_RM1K",
        < 3_000m => "RM1K_TO_RM3K",
        < 5_000m => "RM3K_TO_RM5K",
        _ => "OVER_RM5K"
    };

    private static async Task<MinimisedFinancialResilienceContext?> LoadFinancialResilienceAsync(
        ApplicationDbContext db,
        string memberId,
        CancellationToken ct)
    {
        var incomeSince = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-1));
        var incomeRecords = await db.IncomeRecords
            .AsNoTracking()
            .Where(item => item.UserId == memberId && item.RecordDate >= incomeSince)
            .Select(item => new IncomeResilienceRecord(
                item.Amount,
                item.Frequency,
                item.Classification,
                item.Currency == null ? null : item.Currency.Code))
            .ToListAsync(ct);

        var burdens = await db.Burdens
            .AsNoTracking()
            .Where(item => item.UserId == memberId)
            .Select(item => new DebtResilienceRecord(
                item.Balance,
                item.MonthlyPayment,
                item.Currency == null ? null : item.Currency.Code))
            .ToListAsync(ct);

        var cashHoldings = await db.Mines
            .AsNoTracking()
            .Where(item => item.UserId == memberId && item.Category == MineCategory.CashAndDeposits)
            .Select(item => new CashHoldingResilienceRecord(
                item.CurrentValue,
                item.Currency == null ? null : item.Currency.Code))
            .ToListAsync(ct);

        var expenses = await db.Expenses
            .AsNoTracking()
            .Where(item => item.UserId == memberId)
            .Select(item => new ExpenseResilienceRecord(
                item.Amount,
                item.Frequency,
                item.Currency == null ? null : item.Currency.Code))
            .ToListAsync(ct);

        if (incomeRecords.Count == 0 && burdens.Count == 0 && cashHoldings.Count == 0 && expenses.Count == 0)
        {
            return null;
        }

        var recurringIncomeRecords = incomeRecords
            .Where(item => item.Amount > 0m &&
                (item.Classification is IncomeClass.Active or IncomeClass.PassiveMineGenerated) &&
                (item.Frequency is RecordFrequency.Monthly or RecordFrequency.Annual))
            .ToList();
        var monthlyIncome = recurringIncomeRecords.Sum(item =>
            MemberRecordService.MonthlyEquivalent(item.Amount, item.Frequency));
        var incomeStabilityBand = recurringIncomeRecords.Count > 0
            ? "RECURRING_INCOME_RECORDED"
            : incomeRecords.Count > 0 && incomeRecords.All(item =>
                item.Classification == IncomeClass.NonRecurring || item.Frequency == RecordFrequency.OneOff)
                ? "NON_RECURRING_ONLY"
                : "UNKNOWN";

        var recordedCommitments = burdens
            .Where(item => item.Balance > 0m || item.MonthlyPayment > 0m)
            .ToList();
        var debtCommitmentStatus = recordedCommitments.Count > 0
            ? "RECORDED"
            : burdens.Count > 0 ? "NO_CURRENT_COMMITMENT_RECORDED" : "NONE_RECORDED";
        var debtServiceCapacityBand = GetDebtServiceCapacityBand(
            recordedCommitments,
            recurringIncomeRecords,
            monthlyIncome);

        var recurringExpenses = expenses
            .Where(item => item.Amount > 0m &&
                (item.Frequency is RecordFrequency.Monthly or RecordFrequency.Annual))
            .ToList();
        var monthlyExpenses = recurringExpenses.Sum(item =>
            MemberRecordService.MonthlyEquivalent(item.Amount, item.Frequency));
        var cashBufferBand = GetCashBufferBand(cashHoldings, recurringExpenses, monthlyExpenses);

        return new MinimisedFinancialResilienceContext(
            DebtCommitmentStatus: debtCommitmentStatus,
            IncomeStabilityBand: incomeStabilityBand,
            CashBufferBand: cashBufferBand,
            DebtServiceCapacityBand: debtServiceCapacityBand);
    }

    private static string GetDebtServiceCapacityBand(
        IReadOnlyCollection<DebtResilienceRecord> recordedCommitments,
        IReadOnlyCollection<IncomeResilienceRecord> recurringIncomeRecords,
        decimal monthlyIncome)
    {
        if (recordedCommitments.Count == 0)
        {
            return "NO_RECORDED_COMMITMENT";
        }

        if (recordedCommitments.Any(item => item.Balance > 0m && item.MonthlyPayment <= 0m) ||
            recordedCommitments.Any(item => !IsMyr(item.CurrencyCode)) ||
            recurringIncomeRecords.Count == 0 ||
            recurringIncomeRecords.Any(item => !IsMyr(item.CurrencyCode)) ||
            monthlyIncome <= 0m)
        {
            return "UNKNOWN";
        }

        var monthlyDebtPayments = recordedCommitments.Sum(item => item.MonthlyPayment);
        var ratio = monthlyDebtPayments / monthlyIncome;
        return ratio switch
        {
            < 0.20m => "UNDER_20_PCT",
            < 0.40m => "20_TO_40_PCT",
            < 0.60m => "40_TO_60_PCT",
            _ => "OVER_60_PCT"
        };
    }

    private static string GetCashBufferBand(
        IReadOnlyCollection<CashHoldingResilienceRecord> cashHoldings,
        IReadOnlyCollection<ExpenseResilienceRecord> recurringExpenses,
        decimal monthlyExpenses)
    {
        if (cashHoldings.Count == 0 || recurringExpenses.Count == 0 || monthlyExpenses <= 0m ||
            cashHoldings.Any(item => item.CurrentValue < 0m || !IsMyr(item.CurrencyCode)) ||
            recurringExpenses.Any(item => !IsMyr(item.CurrencyCode)))
        {
            return "UNKNOWN";
        }

        var cashMonths = cashHoldings.Sum(item => item.CurrentValue) / monthlyExpenses;
        return cashMonths switch
        {
            < 1m => "UNDER_1_MONTH",
            < 3m => "1_TO_3_MONTHS",
            < 6m => "3_TO_6_MONTHS",
            _ => "OVER_6_MONTHS"
        };
    }

    private static bool IsMyr(string? currencyCode) =>
        string.Equals(currencyCode, "MYR", StringComparison.OrdinalIgnoreCase);

    private static string ToWeightBand(decimal weightPct) => weightPct switch
    {
        <= 0m => "UNKNOWN",
        < 5m => "UNDER_5_PCT",
        < 15m => "5_TO_15_PCT",
        < 30m => "15_TO_30_PCT",
        _ => "OVER_30_PCT"
    };

    private static string ToMyrAssetBand(decimal totalValue) => totalValue switch
    {
        <= 0m => "UNKNOWN",
        < 10_000m => "BELOW_RM10K",
        < 50_000m => "RM10K_TO_RM50K",
        < 100_000m => "RM50K_TO_RM100K",
        < 250_000m => "RM100K_TO_RM250K",
        < 500_000m => "RM250K_TO_RM500K",
        < 1_000_000m => "RM500K_TO_RM1M",
        _ => "ABOVE_RM1M"
    };

    private static AssetIdentifierType MapAssetIdentifierType(MineCategory category, MineType type, string? marketCode)
    {
        if (type == MineType.EpfKwsp) return AssetIdentifierType.EPF_ACCOUNT;
        if (category == MineCategory.CashAndDeposits) return AssetIdentifierType.CASH_ACCOUNT;
        if (category == MineCategory.Property) return AssetIdentifierType.PROPERTY_ID;
        if (type == MineType.Gold) return AssetIdentifierType.GOLD_ACCOUNT;
        if (type == MineType.Silver) return AssetIdentifierType.SILVER_ACCOUNT;
        if (type == MineType.Cryptocurrency) return AssetIdentifierType.CRYPTO_SYMBOL;
        if (type is MineType.UnitTrustAsb or MineType.UnitTrustGeneral) return AssetIdentifierType.UNIT_TRUST_CODE;
        if (type == MineType.Reit) return AssetIdentifierType.REIT_TICKER;
        if (type == MineType.Etf) return AssetIdentifierType.ETF_TICKER;
        if (type == MineType.StocksUs) return AssetIdentifierType.US_TICKER;
        if (type == MineType.Stocks)
        {
            return marketCode is "NYSE" or "NASDAQ"
                ? AssetIdentifierType.US_TICKER
                : AssetIdentifierType.BURSA_TICKER;
        }

        return AssetIdentifierType.OTHER;
    }

    private static string DetermineCoverageStatus(
        CrystalBallRetrievalRequest request,
        CrystalBallPortfolioSnapshot? portfolio)
    {
        if (!request.PortfolioOptIn || !request.MemberAiProcessingConsent)
        {
            return "NO_PORTFOLIO";
        }

        if (portfolio is null || portfolio.Holdings.Count == 0)
        {
            return "EMPTY_PORTFOLIO";
        }

        var hasUnmapped = portfolio.Holdings.Any(h => h.OmmSectorId is null);
        return hasUnmapped ? "PARTIAL" : "FULL";
    }
}
