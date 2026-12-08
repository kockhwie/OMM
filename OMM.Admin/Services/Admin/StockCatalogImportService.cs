using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using OMM.Admin.Data;
using OMM.Shared.Imports;
using OMM.Shared.Models.MasterData;

namespace OMM.Admin.Services.Admin;

public sealed class StockCatalogImportService(IDbContextFactory<MasterDataDbContext> dbContextFactory)
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<StockCatalogImportPreview> PreviewAsync(
        StockCatalogCsvParseResult parseResult,
        StockCatalogImportMode mode,
        int? reconcileMarketId,
        DateOnly? asOfDate = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var references = await LoadReferencesAsync(db, cancellationToken);
        var previewDate = asOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return StockCatalogImportProcessor.CreatePreview(parseResult, mode, references, reconcileMarketId, previewDate);
    }

    public async Task<Guid> ApplyAsync(
        StockCatalogCsvParseResult parseResult,
        StockCatalogImportPreview reviewedPreview,
        byte[] fileContents,
        string fileName,
        string sourceReference,
        DateOnly? asOfDate,
        string? userId,
        CancellationToken cancellationToken = default)
    {
        if (fileContents.Length == 0 || fileContents.Length > 10 * 1024 * 1024)
        {
            throw new ArgumentException("The uploaded CSV must be between 1 byte and 10 MB.", nameof(fileContents));
        }
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255)
        {
            throw new ArgumentException("A valid CSV file name is required.", nameof(fileName));
        }
        if (string.IsNullOrWhiteSpace(sourceReference) || sourceReference.Trim().Length > 300)
        {
            throw new ArgumentException("A source/provider reference of 1–300 characters is required.", nameof(sourceReference));
        }
        if (reviewedPreview.Mode == StockCatalogImportMode.FullReconcile
            && !reviewedPreview.ReconcileMarketId.HasValue)
        {
            throw new ArgumentException("Full reconcile requires a market scope.", nameof(reviewedPreview));
        }
        if (asOfDate.HasValue && asOfDate != reviewedPreview.AsOfDate)
        {
            throw new InvalidOperationException("The as-of date changed after preview. Review the refreshed preview before applying.");
        }

        await using var previewDb = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var references = await LoadReferencesAsync(previewDb, cancellationToken);
        var currentPreview = StockCatalogImportProcessor.CreatePreview(
            parseResult,
            reviewedPreview.Mode,
            references,
            reviewedPreview.ReconcileMarketId,
            reviewedPreview.AsOfDate);
        if (!currentPreview.CanApply)
        {
            throw new InvalidOperationException("The current preview contains errors. Correct them before applying the import.");
        }
        if (!string.Equals(SerializePreview(currentPreview), SerializePreview(reviewedPreview), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The catalogue changed after preview. Review the refreshed preview before applying.");
        }

        var batchId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var strategyDb = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var transactionReferences = await LoadReferencesAsync(db, cancellationToken);
            var transactionPreview = StockCatalogImportProcessor.CreatePreview(
                parseResult,
                reviewedPreview.Mode,
                transactionReferences,
                reviewedPreview.ReconcileMarketId,
                reviewedPreview.AsOfDate);
            if (!transactionPreview.CanApply
                || !string.Equals(SerializePreview(transactionPreview), SerializePreview(reviewedPreview), StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The catalogue changed after preview. Review the refreshed preview before applying.");
            }

            var batch = new StockCatalogImportBatch
            {
                Id = batchId,
                FileName = Path.GetFileName(fileName),
                FileSha256 = Convert.ToHexString(SHA256.HashData(fileContents)),
                SourceReference = sourceReference.Trim(),
                AsOfDate = asOfDate,
                Mode = reviewedPreview.Mode,
                ReconcileMarketId = reviewedPreview.ReconcileMarketId,
                InsertedCount = transactionPreview.InsertCount,
                UpdatedCount = transactionPreview.UpdateCount,
                UnchangedCount = transactionPreview.UnchangedCount,
                SuccessorCount = transactionPreview.SuccessorCount,
                DeactivatedCount = transactionPreview.DeactivateCount,
                CreatedAt = now,
                CreatedByUserId = userId,
                IsDeleted = false
            };
            db.StockCatalogImportBatches.Add(batch);
            await db.SaveChangesAsync(cancellationToken);

            foreach (var item in transactionPreview.Rows.Where(row => row.Action != StockCatalogImportAction.Error
                && (row.Action != StockCatalogImportAction.Unchanged || row.Listing?.PricePerShare is not null)))
            {
                switch (item.Action)
                {
                    case StockCatalogImportAction.Insert:
                        await InsertAsync(db, batch, item, userId, now, cancellationToken);
                        break;
                    case StockCatalogImportAction.Update:
                        await UpdateAsync(db, batch, item, userId, now, cancellationToken);
                        break;
                    case StockCatalogImportAction.CreateSuccessor:
                        await CreateSuccessorAsync(db, batch, item, userId, now, cancellationToken);
                        break;
                    case StockCatalogImportAction.Deactivate:
                        await DeactivateAsync(db, batch, item, userId, now, transactionPreview.AsOfDate, cancellationToken);
                        break;
                    case StockCatalogImportAction.Unchanged:
                        await RecordPriceObservationOnlyAsync(db, batch, item, userId, now, cancellationToken);
                        break;
                    default:
                        throw new InvalidOperationException($"Unsupported import action '{item.Action}'.");
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        return batchId;
    }

    public async Task<IReadOnlyList<StockCatalogImportBatch>> GetRecentBatchesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.StockCatalogImportBatches.AsNoTracking()
            .OrderByDescending(batch => batch.CreatedAt)
            .Take(20)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Market>> GetActiveMarketsAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Markets.AsNoTracking()
            .Where(market => market.IsActive && !market.IsDeleted
                && market.Exchange.IsActive && !market.Exchange.IsDeleted
                && market.Exchange.Country.IsActive && !market.Exchange.Country.IsDeleted)
            .Include(market => market.Exchange)
                .ThenInclude(exchange => exchange.Country)
            .OrderBy(market => market.Exchange.Country.CountryCode)
            .ThenBy(market => market.Exchange.ExchangeCode)
            .ThenBy(market => market.MarketCode)
            .ToListAsync(cancellationToken);
    }

    public async Task RollbackAsync(Guid batchId, string? userId, CancellationToken cancellationToken = default)
    {
        await using var strategyDb = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var batch = await db.StockCatalogImportBatches
                .SingleOrDefaultAsync(item => item.Id == batchId, cancellationToken)
                ?? throw new InvalidOperationException("The import batch could not be found.");
            if (batch.ReversedAt.HasValue)
            {
                throw new InvalidOperationException("This import batch has already been reversed.");
            }

            var changes = await db.StockCatalogImportChanges
                .Where(change => change.BatchId == batchId)
                .OrderBy(change => change.Id)
                .ToListAsync(cancellationToken);
            var priceObservations = await db.StockPriceObservations.IgnoreQueryFilters()
                .Where(observation => observation.CatalogImportBatchId == batchId)
                .ToListAsync(cancellationToken);
            if (priceObservations.Any(observation => observation.IsDeleted))
            {
                throw new InvalidOperationException("At least one imported price observation is already deleted; the batch cannot be safely reversed.");
            }

            var stockIds = changes.Select(change => change.StockId).Distinct().ToArray();
            var insertedStockIds = changes
                .Where(change => change.BeforeSnapshotJson is null)
                .Select(change => change.StockId)
                .Distinct()
                .ToArray();
            if (insertedStockIds.Length > 0
                && await db.StockPriceObservations.IgnoreQueryFilters()
                    .AnyAsync(observation => insertedStockIds.Contains(observation.StockId)
                        && observation.CatalogImportBatchId != batchId
                        && !observation.IsDeleted, cancellationToken))
            {
                throw new InvalidOperationException("A listing created by this batch has price observations from another batch; the batch cannot be safely reversed.");
            }

            var stocks = await db.Stocks.IgnoreQueryFilters()
                .Where(stock => stockIds.Contains(stock.Id))
                .ToDictionaryAsync(stock => stock.Id, cancellationToken);
            if (stocks.Count != stockIds.Length || stocks.Values.Any(stock => stock.IsDeleted))
            {
                throw new InvalidOperationException("At least one imported listing is missing or deleted; the batch cannot be safely reversed.");
            }

            foreach (var change in changes)
            {
                var current = await CaptureSnapshotAsync(db, stocks[change.StockId], cancellationToken);
                if (!SnapshotsMatch(change.AfterSnapshotJson, current))
                {
                    throw new InvalidOperationException($"Listing {stocks[change.StockId].StockCode} changed after this import. The batch cannot be safely reversed.");
                }
            }

            var now = DateTimeOffset.UtcNow;
            var inactiveDate = DateOnly.FromDateTime(now.UtcDateTime);
            foreach (var change in changes)
            {
                var stock = stocks[change.StockId];
                if (change.BeforeSnapshotJson is null)
                {
                    stock.IsActive = false;
                    stock.ListingEndedOn = inactiveDate;
                    stock.ListingChangeNote = $"Import batch {batchId} was reversed.";
                    stock.CurrentPrice = null;
                    await SyncAliasesAsync(db, stock.Id, [], userId, now, cancellationToken);
                }
                else
                {
                    var before = JsonSerializer.Deserialize<StockCatalogListingSnapshot>(change.BeforeSnapshotJson, SnapshotJsonOptions)
                        ?? throw new InvalidOperationException("The import history contains an invalid before snapshot.");
                    ApplySnapshot(stock, before, HasCurrentPriceSnapshot(change.BeforeSnapshotJson));
                    await SyncAliasesAsync(db, stock.Id, before.Aliases, userId, now, cancellationToken);
                }
                stock.ModifiedAt = now;
                stock.ModifiedByUserId = userId;
            }

            foreach (var observation in priceObservations)
            {
                observation.IsDeleted = true;
                observation.DeletedAt = now;
                observation.DeletedByUserId = userId;
            }

            batch.ReversedAt = now;
            batch.ReversedByUserId = userId;
            batch.ReversalNote = "Reversed by an authorized Admin.";
            batch.ModifiedAt = now;
            batch.ModifiedByUserId = userId;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private static async Task<StockCatalogImportReferenceData> LoadReferencesAsync(
        MasterDataDbContext db,
        CancellationToken cancellationToken)
    {
        var countries = await db.Countries.AsNoTracking()
            .Where(country => country.IsActive && !country.IsDeleted)
            .ToListAsync(cancellationToken);
        var exchanges = await db.Exchanges.AsNoTracking()
            .Where(exchange => exchange.IsActive && !exchange.IsDeleted)
            .ToListAsync(cancellationToken);
        var markets = await db.Markets.AsNoTracking()
            .Where(market => market.IsActive && !market.IsDeleted)
            .ToListAsync(cancellationToken);
        var currencies = await db.Currencies.AsNoTracking()
            .Where(currency => currency.IsActive && !currency.IsDeleted)
            .ToListAsync(cancellationToken);
        var sectors = await db.Sectors.AsNoTracking()
            .Where(sector => sector.IsActive && !sector.IsDeleted)
            .ToListAsync(cancellationToken);
        var subSectors = await db.SubSectors.AsNoTracking()
            .Where(subSector => subSector.IsActive && !subSector.IsDeleted)
            .ToListAsync(cancellationToken);
        var stocks = await db.Stocks.IgnoreQueryFilters().AsNoTracking().ToListAsync(cancellationToken);
        var aliases = await db.StockAliases.IgnoreQueryFilters().AsNoTracking()
            .Where(alias => alias.IsActive && !alias.IsDeleted)
            .ToListAsync(cancellationToken);
        var aliasesByStock = aliases.GroupBy(alias => alias.StockId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)[.. group.Select(alias => alias.AliasText).OrderBy(alias => alias, StringComparer.OrdinalIgnoreCase)]);

        return new StockCatalogImportReferenceData(countries, exchanges, markets, currencies, sectors, subSectors, stocks, aliasesByStock);
    }

    private static async Task InsertAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        StockCatalogImportPreviewItem item,
        string? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var listing = item.Listing ?? throw new InvalidOperationException("The import preview is missing the prepared listing.");
        var stock = CreateStock(listing, userId, now);
        db.Stocks.Add(stock);
        await db.SaveChangesAsync(cancellationToken);
        await AddPriceObservationAsync(db, batch, stock, listing, userId, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await SyncAliasesAsync(db, stock.Id, listing.Aliases, userId, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await AddChangeAsync(db, batch, stock, "Insert", null, cancellationToken);
    }

    private static async Task UpdateAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        StockCatalogImportPreviewItem item,
        string? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var listing = item.Listing ?? throw new InvalidOperationException("The import preview is missing the prepared listing.");
        var stock = await db.Stocks.SingleOrDefaultAsync(candidate => candidate.Id == item.StockId, cancellationToken)
            ?? throw new InvalidOperationException($"Listing {item.StockId} disappeared after preview.");
        var before = await CaptureSnapshotAsync(db, stock, cancellationToken);
        ApplyListing(stock, listing);
        await AddPriceObservationAsync(db, batch, stock, listing, userId, now, cancellationToken);
        stock.ModifiedAt = now;
        stock.ModifiedByUserId = userId;
        await SyncAliasesAsync(db, stock.Id, listing.Aliases, userId, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await AddChangeAsync(db, batch, stock, "Update", before, cancellationToken);
    }

    private static async Task CreateSuccessorAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        StockCatalogImportPreviewItem item,
        string? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var listing = item.Listing ?? throw new InvalidOperationException("The import preview is missing the prepared listing.");
        var predecessor = await db.Stocks.SingleOrDefaultAsync(candidate => candidate.Id == item.PredecessorStockId, cancellationToken)
            ?? throw new InvalidOperationException($"Predecessor listing {item.PredecessorStockId} disappeared after preview.");
        var before = await CaptureSnapshotAsync(db, predecessor, cancellationToken);
        var successor = CreateStock(listing, userId, now);
        db.Stocks.Add(successor);
        await db.SaveChangesAsync(cancellationToken);
        await AddPriceObservationAsync(db, batch, successor, listing, userId, now, cancellationToken);

        predecessor.IsActive = false;
        predecessor.ListingEndedOn = listing.ListingEffectiveFrom;
        predecessor.ListingChangeNote = listing.ListingChangeNote;
        predecessor.SuccessorStockId = successor.Id;
        predecessor.ModifiedAt = now;
        predecessor.ModifiedByUserId = userId;
        await SyncAliasesAsync(db, successor.Id, listing.Aliases, userId, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await AddChangeAsync(db, batch, predecessor, "Supersede", before, cancellationToken);
        await AddChangeAsync(db, batch, successor, "InsertSuccessor", null, cancellationToken);
    }

    private static async Task RecordPriceObservationOnlyAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        StockCatalogImportPreviewItem item,
        string? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var listing = item.Listing ?? throw new InvalidOperationException("The import preview is missing the prepared listing.");
        var stock = await db.Stocks.SingleOrDefaultAsync(candidate => candidate.Id == item.StockId, cancellationToken)
            ?? throw new InvalidOperationException($"Listing {item.StockId} disappeared after preview.");
        var before = await CaptureSnapshotAsync(db, stock, cancellationToken);
        if (!await AddPriceObservationAsync(db, batch, stock, listing, userId, now, cancellationToken))
        {
            return;
        }

        stock.ModifiedAt = now;
        stock.ModifiedByUserId = userId;
        await db.SaveChangesAsync(cancellationToken);
        await AddChangeAsync(db, batch, stock, "PriceObservation", before, cancellationToken);
    }

    private static async Task<bool> AddPriceObservationAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        Stock stock,
        PreparedStockCatalogListing listing,
        string? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (listing.PriceAsOfDate is not DateOnly asOfDate || listing.PricePerShare is not decimal price)
        {
            return false;
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var latestObservation = await db.StockPriceObservations
            .Where(observation => observation.StockId == stock.Id && observation.AsOfDate <= today)
            .OrderByDescending(observation => observation.AsOfDate)
            .ThenByDescending(observation => observation.CreatedAt)
            .ThenByDescending(observation => observation.Id)
            .Select(observation => new { observation.AsOfDate })
            .FirstOrDefaultAsync(cancellationToken);
        if (asOfDate <= today && (latestObservation is null || asOfDate >= latestObservation.AsOfDate))
        {
            stock.CurrentPrice = decimal.Round(price, 4, MidpointRounding.AwayFromZero);
        }

        db.StockPriceObservations.Add(new StockPriceObservation
        {
            StockId = stock.Id,
            AsOfDate = asOfDate,
            PricePerShare = price,
            CurrencyCode = listing.CurrencyCode,
            SourceReference = batch.SourceReference,
            CatalogImportBatchId = batch.Id,
            CreatedAt = now,
            CreatedByUserId = userId,
            IsDeleted = false
        });
        return true;
    }

    private static async Task DeactivateAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        StockCatalogImportPreviewItem item,
        string? userId,
        DateTimeOffset now,
        DateOnly? asOfDate,
        CancellationToken cancellationToken)
    {
        var stock = await db.Stocks.SingleOrDefaultAsync(candidate => candidate.Id == item.StockId, cancellationToken)
            ?? throw new InvalidOperationException($"Listing {item.StockId} disappeared after preview.");
        var before = await CaptureSnapshotAsync(db, stock, cancellationToken);
        var inactiveDate = asOfDate ?? DateOnly.FromDateTime(now.UtcDateTime);
        if (stock.ListingEffectiveFrom.HasValue && inactiveDate <= stock.ListingEffectiveFrom)
        {
            throw new InvalidOperationException($"Listing {stock.StockCode} cannot be deactivated before its effective-from date.");
        }
        stock.IsActive = false;
        stock.ListingEndedOn = inactiveDate;
        stock.ListingChangeNote = $"Deactivated by full reconcile batch {batch.Id}.";
        stock.ModifiedAt = now;
        stock.ModifiedByUserId = userId;
        await db.SaveChangesAsync(cancellationToken);
        await AddChangeAsync(db, batch, stock, "Deactivate", before, cancellationToken);
    }

    private static Stock CreateStock(PreparedStockCatalogListing listing, string? userId, DateTimeOffset now) => new()
    {
        StockCode = listing.StockCode,
        ShortName_EN = listing.ShortNameEn,
        LegalName_EN = listing.LegalNameEn,
        LegalName_ZH_TW = listing.LegalNameZhTw,
        LegalName_ZH_CN = listing.LegalNameZhCn,
        IsinCode = listing.IsinCode,
        RicCode = listing.RicCode,
        YahooSymbol = listing.YahooSymbol,
        MarketId = listing.MarketId,
        SecurityType = listing.SecurityType,
        SectorId = listing.SectorId,
        SubSectorId = listing.SubSectorId,
        Currency = listing.CurrencyCode,
        IsActive = listing.IsActive,
        ListingEffectiveFrom = listing.ListingEffectiveFrom,
        ListingEndedOn = listing.ListingEndedOn,
        ListingChangeNote = listing.ListingChangeNote,
        WarrantUnderlyingStockId = listing.WarrantUnderlyingStockId,
        WarrantExpiryDate = listing.WarrantExpiryDate,
        WarrantExercisePrice = listing.WarrantExercisePrice,
        WarrantConversionRatio = listing.WarrantConversionRatio,
        CreatedAt = now,
        CreatedByUserId = userId,
        IsDeleted = false
    };

    private static void ApplyListing(Stock stock, PreparedStockCatalogListing listing)
    {
        stock.StockCode = listing.StockCode;
        stock.ShortName_EN = listing.ShortNameEn;
        stock.LegalName_EN = listing.LegalNameEn;
        stock.LegalName_ZH_TW = listing.LegalNameZhTw;
        stock.LegalName_ZH_CN = listing.LegalNameZhCn;
        stock.IsinCode = listing.IsinCode;
        stock.RicCode = listing.RicCode;
        stock.YahooSymbol = listing.YahooSymbol;
        stock.MarketId = listing.MarketId;
        stock.SecurityType = listing.SecurityType;
        stock.SectorId = listing.SectorId;
        stock.SubSectorId = listing.SubSectorId;
        stock.Currency = listing.CurrencyCode;
        stock.IsActive = listing.IsActive;
        stock.ListingEffectiveFrom = listing.ListingEffectiveFrom;
        stock.ListingEndedOn = listing.ListingEndedOn;
        stock.ListingChangeNote = listing.ListingChangeNote;
        stock.WarrantUnderlyingStockId = listing.WarrantUnderlyingStockId;
        stock.WarrantExpiryDate = listing.WarrantExpiryDate;
        stock.WarrantExercisePrice = listing.WarrantExercisePrice;
        stock.WarrantConversionRatio = listing.WarrantConversionRatio;
    }

    private static async Task AddChangeAsync(
        MasterDataDbContext db,
        StockCatalogImportBatch batch,
        Stock stock,
        string action,
        StockCatalogListingSnapshot? before,
        CancellationToken cancellationToken)
    {
        var after = await CaptureSnapshotAsync(db, stock, cancellationToken);
        db.StockCatalogImportChanges.Add(new StockCatalogImportChange
        {
            BatchId = batch.Id,
            StockId = stock.Id,
            Action = action,
            BeforeSnapshotJson = before is null ? null : SerializeSnapshot(before),
            AfterSnapshotJson = SerializeSnapshot(after)
        });
    }

    private static async Task<StockCatalogListingSnapshot> CaptureSnapshotAsync(
        MasterDataDbContext db,
        Stock stock,
        CancellationToken cancellationToken)
    {
        var aliases = await db.StockAliases.IgnoreQueryFilters().AsNoTracking()
            .Where(alias => alias.StockId == stock.Id && alias.IsActive && !alias.IsDeleted)
            .OrderBy(alias => alias.AliasText)
            .Select(alias => alias.AliasText)
            .ToArrayAsync(cancellationToken);
        return new StockCatalogListingSnapshot(
            stock.StockCode,
            stock.ShortName_EN,
            stock.LegalName_EN,
            stock.LegalName_ZH_TW,
            stock.LegalName_ZH_CN,
            stock.IsinCode,
            stock.RicCode,
            stock.YahooSymbol,
            stock.MarketId,
            stock.SecurityType,
            stock.SectorId,
            stock.SubSectorId,
            stock.Currency,
            stock.IsActive,
            stock.ListingEffectiveFrom,
            stock.ListingEndedOn,
            stock.ListingChangeNote,
            stock.SuccessorStockId,
            stock.WarrantUnderlyingStockId,
            stock.WarrantExpiryDate,
            stock.WarrantExercisePrice,
            stock.WarrantConversionRatio,
            aliases,
            stock.CurrentPrice);
    }

    private static void ApplySnapshot(Stock stock, StockCatalogListingSnapshot snapshot, bool hasCurrentPrice)
    {
        stock.StockCode = snapshot.StockCode;
        stock.ShortName_EN = snapshot.ShortNameEn;
        stock.LegalName_EN = snapshot.LegalNameEn;
        stock.LegalName_ZH_TW = snapshot.LegalNameZhTw;
        stock.LegalName_ZH_CN = snapshot.LegalNameZhCn;
        stock.IsinCode = snapshot.IsinCode;
        stock.RicCode = snapshot.RicCode;
        stock.YahooSymbol = snapshot.YahooSymbol;
        stock.MarketId = snapshot.MarketId;
        stock.SecurityType = snapshot.SecurityType;
        stock.SectorId = snapshot.SectorId;
        stock.SubSectorId = snapshot.SubSectorId;
        stock.Currency = snapshot.Currency;
        stock.IsActive = snapshot.IsActive;
        stock.ListingEffectiveFrom = snapshot.ListingEffectiveFrom;
        stock.ListingEndedOn = snapshot.ListingEndedOn;
        stock.ListingChangeNote = snapshot.ListingChangeNote;
        stock.SuccessorStockId = snapshot.SuccessorStockId;
        stock.WarrantUnderlyingStockId = snapshot.WarrantUnderlyingStockId;
        stock.WarrantExpiryDate = snapshot.WarrantExpiryDate;
        stock.WarrantExercisePrice = snapshot.WarrantExercisePrice;
        stock.WarrantConversionRatio = snapshot.WarrantConversionRatio;
        if (hasCurrentPrice)
        {
            stock.CurrentPrice = snapshot.CurrentPrice;
        }
    }

    private static async Task SyncAliasesAsync(
        MasterDataDbContext db,
        int stockId,
        IReadOnlyCollection<string> aliases,
        string? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var existingAliases = await db.StockAliases.IgnoreQueryFilters()
            .Where(alias => alias.StockId == stockId)
            .ToListAsync(cancellationToken);
        foreach (var existing in existingAliases)
        {
            var keep = aliases.FirstOrDefault(alias => string.Equals(alias, existing.AliasText, StringComparison.OrdinalIgnoreCase));
            if (keep is null)
            {
                if (!existing.IsDeleted)
                {
                    existing.IsActive = false;
                    existing.IsDeleted = true;
                    existing.DeletedAt = now;
                    existing.DeletedByUserId = userId;
                }
                continue;
            }

            existing.AliasText = keep;
            existing.IsActive = true;
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            existing.DeletedByUserId = null;
            existing.ModifiedAt = now;
            existing.ModifiedByUserId = userId;
        }

        foreach (var alias in aliases.Where(alias => !existingAliases.Any(existing => string.Equals(existing.AliasText, alias, StringComparison.OrdinalIgnoreCase))))
        {
            db.StockAliases.Add(new StockAlias
            {
                StockId = stockId,
                AliasText = alias,
                AliasType = "AlternateName",
                IsActive = true,
                CreatedAt = now,
                CreatedByUserId = userId
            });
        }
    }

    private static string SerializePreview(StockCatalogImportPreview preview) => JsonSerializer.Serialize(preview, SnapshotJsonOptions);
    private static string SerializeSnapshot(StockCatalogListingSnapshot snapshot) => JsonSerializer.Serialize(snapshot, SnapshotJsonOptions);

    private static bool SnapshotsMatch(string expectedJson, StockCatalogListingSnapshot current)
    {
        var expected = JsonNode.Parse(expectedJson);
        var actual = JsonNode.Parse(SerializeSnapshot(current));
        if (expected is JsonObject expectedObject
            && !expectedObject.Any(property => string.Equals(property.Key, "currentPrice", StringComparison.OrdinalIgnoreCase))
            && actual is JsonObject actualObject)
        {
            foreach (var property in actualObject.Select(property => property.Key)
                .Where(name => string.Equals(name, "currentPrice", StringComparison.OrdinalIgnoreCase))
                .ToArray())
            {
                actualObject.Remove(property);
            }
        }

        return JsonNode.DeepEquals(expected, actual);
    }

    private static bool HasCurrentPriceSnapshot(string snapshotJson)
    {
        using var document = JsonDocument.Parse(snapshotJson);
        return document.RootElement.EnumerateObject()
            .Any(property => string.Equals(property.Name, "currentPrice", StringComparison.OrdinalIgnoreCase));
    }

    private sealed record StockCatalogListingSnapshot(
        string StockCode,
        string ShortNameEn,
        string? LegalNameEn,
        string? LegalNameZhTw,
        string? LegalNameZhCn,
        string? IsinCode,
        string? RicCode,
        string? YahooSymbol,
        int MarketId,
        StockSecurityType SecurityType,
        int? SectorId,
        int? SubSectorId,
        string Currency,
        bool IsActive,
        DateOnly? ListingEffectiveFrom,
        DateOnly? ListingEndedOn,
        string? ListingChangeNote,
        int? SuccessorStockId,
        int? WarrantUnderlyingStockId,
        DateOnly? WarrantExpiryDate,
        decimal? WarrantExercisePrice,
        decimal? WarrantConversionRatio,
        IReadOnlyList<string> Aliases,
        decimal? CurrentPrice = null);
}
