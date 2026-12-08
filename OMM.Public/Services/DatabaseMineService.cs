using System.Globalization;
using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;
using OMM.Public.Models;
using OMM.Public.Validation;
using OMM.Shared.Models.MasterData;
using OMM.Shared.Models.Finance;

namespace OMM.Public.Services;

public sealed class DatabaseMineService(
    IMineRepository repository,
    IDbContextFactory<ApplicationDbContext> dbContextFactory,
    IMinerProfileService profileService,
    StockHoldingValuationService? valuationService = null,
    StockTradeService? stockTradeService = null)
{
    public async Task<List<Mine>> GetMinesAsync(CancellationToken cancellationToken = default)
    {
        var entities = await repository.GetMinesAsync(cancellationToken);
        var mines = entities.Select(MapMine).ToList();
        await ApplyCurrentStockValuationsAsync(entities, mines, cancellationToken);
        return mines;
    }

    public async Task<Mine?> GetMineByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(id, out var mineId)
            || await repository.GetMineAsync(mineId, cancellationToken) is not { } entity)
        {
            return null;
        }

        var mine = MapMine(entity);
        await ApplyCurrentStockValuationsAsync([entity], [mine], cancellationToken);
        return mine;
    }

    private async Task ApplyCurrentStockValuationsAsync(
        IReadOnlyList<MineEntity> entities,
        List<Mine> mines,
        CancellationToken cancellationToken)
    {
        var stockMineIndexes = entities
            .Select((entity, index) => (entity, index))
            .Where(item => mines[item.index].Type is MineType.Stocks or MineType.StocksUs or MineType.Reit or MineType.Etf)
            .Select(item =>
            {
                var ids = item.entity.Positions
                    .Where(position => position.StockId.HasValue)
                    .Select(position => position.StockId!.Value)
                    .Distinct()
                    .ToArray();
                return (item.entity, item.index, StockId: ids.Length == 1 ? (int?)ids[0] : null, IsAmbiguous: ids.Length > 1);
            })
            .Where(item => !item.IsAmbiguous)
            .ToArray();
        if (stockMineIndexes.Length == 0)
        {
            return;
        }

        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null)
        {
            return;
        }

        var stockIds = stockMineIndexes
            .Where(item => item.StockId.HasValue)
            .Select(item => item.StockId!.Value)
            .Distinct()
            .ToArray();
        var mineIds = stockMineIndexes
            .Select(item => Guid.TryParse(mines[item.index].Id, out var mineId) ? mineId : (Guid?)null)
            .Where(mineId => mineId.HasValue)
            .Select(mineId => mineId!.Value)
            .ToArray();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var memberValuations = valuationService is null
            ? new Dictionary<Guid, ResolvedStockHoldingValuation>()
            : await valuationService.ResolveManyAsync(profile.UserId, mineIds, today, cancellationToken);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var observations = await db.StockPriceObservations.AsNoTracking()
            .Where(observation => stockIds.Contains(observation.StockId) && observation.AsOfDate <= today)
            .OrderByDescending(observation => observation.AsOfDate)
            .ThenByDescending(observation => observation.CreatedAt)
            .ThenByDescending(observation => observation.Id)
            .ToListAsync(cancellationToken);
        var latestObservations = observations
            .GroupBy(observation => observation.StockId)
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var item in stockMineIndexes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mine = mines[item.index];
            var entity = item.entity;
            var sharedPrice = item.StockId.HasValue
                ? latestObservations.GetValueOrDefault(item.StockId.Value)
                : null;
            if (sharedPrice is not null
                && !string.Equals(sharedPrice.CurrencyCode, mine.Currency, StringComparison.OrdinalIgnoreCase))
            {
                sharedPrice = null;
            }
            var memberValuation = Guid.TryParse(mine.Id, out var mineId)
                ? memberValuations.GetValueOrDefault(mineId)
                : null;

            var metadata = mine.Metadata ?? new MineMetadata();
            var legacyPrice = metadata.CurrentSharePrice;
            decimal? currentPrice;
            DateOnly? priceDate;
            string? source;
            bool isOverride;
            var resetToShared = memberValuation?.Action == StockHoldingValuationAction.ResetToSharedReference;
            if (memberValuation?.Action == StockHoldingValuationAction.PriceOverride)
            {
                currentPrice = memberValuation.PricePerShare;
                priceDate = memberValuation.ValuationDate;
                source = memberValuation.SourceReference;
                isOverride = true;
            }
            else if (sharedPrice is not null)
            {
                currentPrice = sharedPrice.PricePerShare;
                priceDate = sharedPrice.AsOfDate;
                source = sharedPrice.SourceReference;
                isOverride = false;
            }
            else if (!resetToShared && legacyPrice.HasValue)
            {
                currentPrice = legacyPrice;
                priceDate = null;
                source = "Legacy member-entered value";
                isOverride = true;
            }
            else
            {
                currentPrice = null;
                priceDate = memberValuation?.ValuationDate;
                source = resetToShared ? "No shared reference available" : null;
                isOverride = false;
            }

            mine.CurrentSharePrice = currentPrice;
            mine.CurrentSharePriceAsOfDate = priceDate;
            mine.CurrentSharePriceSource = source;
            mine.IsMemberPriceOverride = isOverride;
            mine.HasCurrentValuation = currentPrice.HasValue || (!resetToShared && mine.CurrentValue > 0m);

            if (!currentPrice.HasValue && resetToShared)
            {
                mine.CurrentValue = 0m;
                mine.Growth = 0m;
                mine.GrowthPct = 0m;
                continue;
            }

            if (!currentPrice.HasValue)
            {
                continue;
            }

            var positionSummary = stockTradeService is not null && Guid.TryParse(mine.Id, out mineId)
                ? (await stockTradeService.GetPositionLedgerAsync(profile.UserId, mineId: mineId, cancellationToken: cancellationToken)).Summary
                : null;
            var quantity = positionSummary is not null
                && positionSummary.ActiveTradeCount + positionSummary.VoidedTradeCount > 0
                ? positionSummary.SharesHeld
                : ResolveLegacyShareQuantity(metadata, entity.Positions);
            if (quantity is null)
            {
                continue;
            }

            mine.CurrentValue = decimal.Round(currentPrice.Value * quantity.Value, 2, MidpointRounding.AwayFromZero);
            mine.Growth = mine.CurrentValue - mine.PurchaseCost;
            mine.GrowthPct = mine.PurchaseCost > 0m
                ? Math.Round(mine.Growth / mine.PurchaseCost * 100m, 4, MidpointRounding.AwayFromZero)
                : 0m;
        }
    }

    private static decimal? ResolveLegacyShareQuantity(MineMetadata metadata, IEnumerable<MinePositionEntity> positions)
    {
        if (metadata.SharesOwned is > 0)
        {
            return metadata.SharesOwned.Value;
        }

        var quantity = positions.FirstOrDefault(position => position.StockId.HasValue)?.Quantity;
        return decimal.TryParse(quantity, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) && parsed > 0m
            ? parsed
            : null;
    }

    public async Task<string> AddMineAsync(Mine mine, CancellationToken cancellationToken = default)
    {
        PublicInputValidator.ValidateDisplayText("Mine name", mine.Name);
        PublicInputValidator.ValidateDisplayText("Holdings / details", mine.Holdings, optional: true);

        if (!FormatHelper.GetTypesForCategory(mine.Category).Contains(mine.Type))
        {
            throw new ArgumentException(
                $"'{FormatHelper.MineTypeLabel(mine.Type)}' is not a valid asset type for the '{FormatHelper.CategoryLabel(mine.Category)}' category.",
                nameof(mine));
        }

        var profile = await profileService.GetCurrentAsync(cancellationToken)
            ?? throw new InvalidOperationException("Complete your miner profile before adding a mine.");
        if (!profile.CurrencyId.HasValue || string.IsNullOrWhiteSpace(profile.CurrencyCode))
        {
            throw new InvalidOperationException("Choose a base currency in Settings before adding a Mine.");
        }

        var requiresCatalogueStock = IsCatalogueSecurityType(mine.Type);
        if (requiresCatalogueStock != mine.StockId.HasValue)
        {
            throw new ArgumentException("Select an active catalogue security for this stock holding.", nameof(mine));
        }

        if (mine.StockId.HasValue && mine.Metadata?.CurrentSharePrice is <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(mine),
                "Enter a current share price greater than zero, or leave it blank.");
        }

        var currencyCode = string.IsNullOrWhiteSpace(mine.Currency) ? profile.CurrencyCode : mine.Currency;
        if (string.IsNullOrWhiteSpace(currencyCode))
        {
            throw new InvalidOperationException("Select a base currency in your profile before adding a mine.");
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        if (mine.StockId is int stockId)
        {
            var selectedStock = await db.Stocks
                .AsNoTracking()
                .Where(stock => stock.Id == stockId
                    && stock.IsActive && !stock.IsDeleted
                    && stock.Market.IsActive && !stock.Market.IsDeleted
                    && stock.Market.Exchange.IsActive && !stock.Market.Exchange.IsDeleted
                    && stock.Market.Exchange.Country.IsActive && !stock.Market.Exchange.Country.IsDeleted)
                .Select(stock => new
                {
                    stock.StockCode,
                    stock.Currency,
                    stock.Market.Exchange.Country.CountryCode
                })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new ArgumentException("The selected catalogue security is no longer available.", nameof(mine));

            var expectedCountryCode = mine.Type == MineType.StocksUs ? "US" : "MY";
            if (!string.Equals(selectedStock.CountryCode, expectedCountryCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The selected security does not belong to the market for this asset type.", nameof(mine));
            }

            if (!string.Equals(mine.Metadata?.StockCode?.Trim(), selectedStock.StockCode, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The selected security code does not match the catalogue listing.", nameof(mine));
            }

            if (!string.IsNullOrWhiteSpace(mine.Currency)
                && !string.Equals(mine.Currency, selectedStock.Currency, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("The holding currency must match the selected security's listing currency.", nameof(mine));
            }

            currencyCode = selectedStock.Currency;
            if (mine.Type is (MineType.Stocks or MineType.Reit or MineType.Etf)
                && mine.Metadata?.SharesOwned is decimal myShares
                && myShares != decimal.Truncate(myShares))
            {
                throw new ArgumentException("Bursa-listed holdings require a whole share quantity.", nameof(mine));
            }

            if (mine.Metadata?.SharesOwned is not > 0 || mine.PurchaseCost <= 0m)
            {
                throw new ArgumentException("A positive share quantity and purchase cost are required to record the opening balance.", nameof(mine));
            }
        }

        var currency = await db.Currencies.SingleOrDefaultAsync(
            item => item.Code == currencyCode && item.IsActive,
            cancellationToken)
            ?? throw new ArgumentException("The selected currency is not available.", nameof(mine));

        int? institutionId = null;
        if (!string.IsNullOrWhiteSpace(mine.Institution))
        {
            institutionId = await db.Institutions
                .Where(item => item.IsActive && item.InstitutionName_EN == mine.Institution)
                .Select(item => (int?)item.Id)
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new ArgumentException("The selected institution is not available.", nameof(mine));
        }

        var purchaseCost = mine.PurchaseCost;
        var growth = mine.CurrentValue - purchaseCost;
        var growthPct = purchaseCost > 0 ? Math.Round(growth / purchaseCost * 100m, 4) : 0m;
        Guid? linkedBurdenGuid = Guid.TryParse(mine.LinkedBurdenId, out var parsedBurden) ? parsedBurden : null;

        var mineEntity = new MineEntity
        {
            UserId = string.Empty,
            Name = mine.Name.Trim(),
            Category = mine.Category,
            Type = mine.Type,
            InstitutionId = institutionId,
            CurrencyId = currency.Id,
            CurrentValue = mine.CurrentValue,
            PurchaseCost = purchaseCost,
            Growth = growth,
            GrowthPct = growthPct,
            MonthlyIncome = mine.MonthlyIncome,
            Holdings = string.IsNullOrWhiteSpace(mine.Holdings) ? null : mine.Holdings.Trim(),
            MetadataJson = SerializeMineMetadata(
                mine.Metadata,
                clearLegacyStockPrice: mine.StockId.HasValue && mine.Metadata?.CurrentSharePrice is > 0m),
            LinkedBurdenId = linkedBurdenGuid,
            Status = string.IsNullOrWhiteSpace(mine.Status) ? "active" : mine.Status,
            UpdatedOn = DateOnly.FromDateTime(DateTime.UtcNow)
        };

        MineEntity addedEntity;
        if (mine.StockId is int selectedStockId)
        {
            if (stockTradeService is null)
            {
                throw new InvalidOperationException("Stock trade recording is not available.");
            }

            var userId = profile.UserId;
            var now = DateTimeOffset.UtcNow;
            mineEntity.Id = Guid.NewGuid();
            mineEntity.UserId = userId;
            mineEntity.CreatedAt = now;
            mineEntity.IsDeleted = false;

            var quantity = mine.Metadata!.SharesOwned!.Value;
            var unitPrice = decimal.Round(mine.PurchaseCost / quantity, 6, MidpointRounding.AwayFromZero);
            mineEntity.Positions.Add(new MinePositionEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                MineId = mineEntity.Id,
                Label = mine.Name.Trim(),
                PositionType = PositionType.StockLot,
                Quantity = quantity.ToString(CultureInfo.InvariantCulture),
                PurchasePrice = unitPrice,
                StockId = selectedStockId,
                CreatedAt = now,
                IsDeleted = false
            });

            var tradeDate = DateOnly.FromDateTime(DateTime.Today);
            var fxQuote = await stockTradeService.GetFxQuoteAsync(currencyCode, profile.CurrencyCode, tradeDate, cancellationToken);
            var fxSnapshot = new StockTradeFxSnapshotInput(
                profile.CurrencyCode,
                fxQuote?.Rate,
                fxQuote?.RateDate,
                fxQuote?.SourceKind,
                fxQuote?.SourceReference);
            var strategy = db.Database.CreateExecutionStrategy();
            addedEntity = await strategy.ExecuteAsync(async () =>
            {
                await using var transactionDb = await dbContextFactory.CreateDbContextAsync(cancellationToken);
                await using var transaction = await transactionDb.Database.BeginTransactionAsync(cancellationToken);
                transactionDb.Mines.Add(mineEntity);
                await transactionDb.SaveChangesAsync(cancellationToken);
                await stockTradeService.RecordTradeAsync(transactionDb, userId, new RecordStockTradeInput(
                    mineEntity.Id,
                    selectedStockId,
                    StockTradeEntryType.OpeningBalance,
                    tradeDate,
                    quantity,
                    unitPrice,
                    currencyCode,
                    new TradeFeeSnapshotInput(TradeFeeEntryMode.None),
                    FxSnapshot: fxSnapshot,
                    Notes: "Opening balance recorded when adding this Mine."), cancellationToken);
                if (mine.Metadata?.CurrentSharePrice is decimal currentSharePrice && currentSharePrice > 0m)
                {
                    transactionDb.StockHoldingValuations.Add(new StockHoldingValuationEntity
                    {
                        Id = Guid.NewGuid(),
                        UserId = userId,
                        MineId = mineEntity.Id,
                        Action = StockHoldingValuationAction.PriceOverride,
                        ValuationDate = tradeDate,
                        PricePerShare = currentSharePrice,
                        NativeCurrencyCode = currencyCode,
                        SourceReference = "Price entered during holding setup",
                        CreatedAt = now,
                        IsDeleted = false
                    });
                }

                await transactionDb.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return mineEntity;
            });
        }
        else
        {
            addedEntity = await repository.AddMineAsync(mineEntity, cancellationToken);
        }

        if (mine.Type == MineType.ForeignCurrency && mine.ForeignCurrencyTransactions is { Count: > 0 })
        {
            await AddForeignCurrencyTransactionsAsync(addedEntity.Id, mine.ForeignCurrencyTransactions, cancellationToken);
            await RecalculateForeignCurrencySummaryAsync(addedEntity.Id, cancellationToken);
        }

        return addedEntity.Id.ToString();
    }

    private static string? SerializeMineMetadata(MineMetadata? metadata, bool clearLegacyStockPrice)
    {
        if (metadata is null)
        {
            return null;
        }

        if (!clearLegacyStockPrice)
        {
            return System.Text.Json.JsonSerializer.Serialize(metadata);
        }

        var metadataCopy = System.Text.Json.JsonSerializer.Deserialize<MineMetadata>(
            System.Text.Json.JsonSerializer.Serialize(metadata))
            ?? throw new InvalidOperationException("Mine metadata could not be copied for persistence.");
        metadataCopy.CurrentSharePrice = null;
        return System.Text.Json.JsonSerializer.Serialize(metadataCopy);
    }

    public async Task<bool> UpdateMineAsync(
        Mine mine,
        bool archiveRateToHistory = false,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(mine.Id, out var mineId))
        {
            return false;
        }

        PublicInputValidator.ValidateDisplayText("Mine name", mine.Name);
        PublicInputValidator.ValidateDisplayText("Holdings / details", mine.Holdings, optional: true);

        var existingEntity = await repository.GetMineAsync(mineId, cancellationToken);
        if (existingEntity is null)
        {
            return false;
        }

        var existingStockPosition = existingEntity.Positions.FirstOrDefault(position => position.StockId.HasValue);
        if (existingStockPosition?.StockId != mine.StockId)
        {
            throw new InvalidOperationException("A catalogue security cannot be linked or changed while editing an existing Mine.");
        }

        if (existingStockPosition is not null)
        {
            if (mine.Type != existingEntity.Type)
            {
                throw new InvalidOperationException("The asset type of a ledger-backed security cannot be changed.");
            }

            if (!decimal.TryParse(existingStockPosition.Quantity, NumberStyles.Number, CultureInfo.InvariantCulture, out var existingQuantity)
                || mine.Metadata?.SharesOwned != existingQuantity
                || mine.PurchaseCost != existingEntity.PurchaseCost)
            {
                throw new InvalidOperationException("Share quantity and cost basis are recorded in the trade ledger and cannot be changed here.");
            }
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        int? institutionId = null;
        if (!string.IsNullOrWhiteSpace(mine.Institution))
        {
            institutionId = await db.Institutions
                .Where(item => item.IsActive && item.InstitutionName_EN == mine.Institution)
                .Select(item => (int?)item.Id)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var purchaseCost = mine.PurchaseCost;
        var growth = mine.CurrentValue - purchaseCost;
        var growthPct = purchaseCost > 0 ? Math.Round(growth / purchaseCost * 100m, 4) : 0m;
        Guid? linkedBurdenGuid = Guid.TryParse(mine.LinkedBurdenId, out var parsedBurden) ? parsedBurden : null;
        var yieldHistory = archiveRateToHistory
            ? CreatePreviousRateSnapshot(existingEntity)
            : null;

        existingEntity.Name = mine.Name.Trim();
        existingEntity.Category = mine.Category;
        existingEntity.Type = mine.Type;
        existingEntity.InstitutionId = institutionId;
        existingEntity.CurrentValue = mine.CurrentValue;
        existingEntity.PurchaseCost = purchaseCost;
        existingEntity.Growth = growth;
        existingEntity.GrowthPct = growthPct;
        existingEntity.MonthlyIncome = mine.MonthlyIncome;
        existingEntity.Holdings = string.IsNullOrWhiteSpace(mine.Holdings) ? null : mine.Holdings.Trim();
        existingEntity.MetadataJson = mine.Metadata is not null ? System.Text.Json.JsonSerializer.Serialize(mine.Metadata) : null;
        existingEntity.LinkedBurdenId = linkedBurdenGuid;
        existingEntity.Status = string.IsNullOrWhiteSpace(mine.Status) ? "active" : mine.Status;
        existingEntity.UpdatedOn = DateOnly.FromDateTime(DateTime.UtcNow);

        var updated = await repository.UpdateMineAsync(existingEntity, yieldHistory, cancellationToken);
        if (updated is null)
        {
            return false;
        }

        if (mine.Type == MineType.ForeignCurrency && mine.ForeignCurrencyTransactions is { Count: > 0 })
        {
            await UpdateForeignCurrencyPurchaseAsync(mineId, mine.ForeignCurrencyTransactions, cancellationToken);
            await RecalculateForeignCurrencySummaryAsync(mineId, cancellationToken);
        }

        return true;
    }

    private static MineYieldHistoryEntity? CreatePreviousRateSnapshot(MineEntity existingEntity)
    {
        MineMetadata? metadata = null;
        if (!string.IsNullOrWhiteSpace(existingEntity.MetadataJson))
        {
            try
            {
                metadata = System.Text.Json.JsonSerializer.Deserialize<MineMetadata>(existingEntity.MetadataJson);
            }
            catch (System.Text.Json.JsonException)
            {
                return null;
            }
        }

        var previousRate = metadata?.ExpectedDividendRate
            ?? metadata?.InterestRatePct
            ?? metadata?.DividendYieldPct;

        return previousRate is > 0
            ? new MineYieldHistoryEntity
            {
                UserId = string.Empty,
                EffectiveYear = DateTime.UtcNow.Year,
                RecordDate = DateOnly.FromDateTime(DateTime.UtcNow),
                RatePct = previousRate.Value,
                BalanceAtTime = existingEntity.CurrentValue,
                Notes = "Previous rate and balance before mine update"
            }
            : null;
    }

    public async Task<bool> DeleteMineAsync(string id, CancellationToken cancellationToken = default)
    {
        return Guid.TryParse(id, out var mineId)
            && await repository.SoftDeleteMineAsync(mineId, cancellationToken);
    }

    public async Task<SubMine?> AddPositionAsync(
        string mineId,
        SubMine position,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(mineId, out var parsedMineId))
        {
            return null;
        }

        PublicInputValidator.ValidateDisplayText("Position label", position.Label);
        var mine = await repository.GetMineAsync(parsedMineId, cancellationToken);
        if (mine is null)
        {
            return null;
        }

        var entity = await repository.AddPositionAsync(new MinePositionEntity
        {
            UserId = string.Empty,
            MineId = parsedMineId,
            Label = position.Label.Trim(),
            PositionType = InferPositionType(mine.Type, position),
            Principal = position.Principal,
            Rate = position.Rate,
            MaturityDate = ParseDate(position.MaturityDate),
            Quantity = position.Quantity,
            PurchasePrice = position.PurchasePrice
        }, cancellationToken);
        return MapPosition(entity);
    }

    public Task<bool> DeletePositionAsync(
        string mineId,
        string positionId,
        CancellationToken cancellationToken = default)
    {
        return Guid.TryParse(mineId, out var parsedMineId) && Guid.TryParse(positionId, out var parsedPositionId)
            ? repository.SoftDeletePositionAsync(parsedMineId, parsedPositionId, cancellationToken)
            : Task.FromResult(false);
    }

    public async Task<Burden?> GetLinkedBurdenAsync(
        string id,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(id, out var burdenId))
        {
            return null;
        }

        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null)
        {
            return null;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Burdens
            .AsNoTracking()
            .Include(item => item.Currency)
            .SingleOrDefaultAsync(item => item.Id == burdenId && item.UserId == profile.UserId, cancellationToken);
        return entity is null ? null : new Burden
        {
            Id = entity.Id.ToString(),
            Name = entity.Name,
            Type = entity.Type,
            Balance = entity.Balance,
            OriginalAmount = entity.OriginalAmount,
            InterestRate = entity.InterestRate,
            MonthlyPayment = entity.MonthlyPayment,
            Currency = entity.Currency?.Code ?? string.Empty,
            LinkedMineId = entity.LinkedMineId?.ToString(),
            MaturityDate = entity.MaturityDate?.ToString("yyyy-MM-dd")
        };
    }

    private static bool IsCatalogueSecurityType(MineType type) =>
        type is MineType.Stocks or MineType.StocksUs or MineType.Reit or MineType.Etf;

    private static Mine MapMine(MineEntity entity)
    {
        var metadata = string.IsNullOrWhiteSpace(entity.MetadataJson)
            ? null
            : System.Text.Json.JsonSerializer.Deserialize<MineMetadata>(entity.MetadataJson);
        return new Mine
        {
            Id = entity.Id.ToString(),
            Name = entity.Name,
            Category = entity.Category,
            Type = entity.Type,
            Institution = entity.Institution?.InstitutionName_EN,
            StockId = entity.Positions.FirstOrDefault(position => position.StockId.HasValue)?.StockId,
            Currency = entity.Currency?.Code ?? string.Empty,
            CurrentValue = entity.CurrentValue,
            CurrentSharePrice = metadata?.CurrentSharePrice,
            PurchaseCost = entity.PurchaseCost,
            Growth = entity.Growth,
            GrowthPct = entity.GrowthPct,
            MonthlyIncome = entity.MonthlyIncome,
            Holdings = entity.Holdings,
            SubMines = [.. entity.Positions.Select(MapPosition)],
            ForeignCurrencyTransactions = [.. entity.ForeignCurrencyTransactions.Select(MapForeignCurrencyTransaction)],
            LinkedBurdenId = entity.LinkedBurdenId?.ToString(),
            Metadata = metadata,
            Status = entity.Status,
            CreatedAt = entity.CreatedAt.ToString("O"),
            ModifiedAt = entity.ModifiedAt?.ToString("O"),
            UpdatedAt = entity.UpdatedOn.ToString("yyyy-MM-dd")
        };
    }

    private static ForeignCurrencyTransaction MapForeignCurrencyTransaction(ForeignCurrencyTransactionEntity entity) => new()
    {
        Id = entity.Id.ToString(),
        TransactionType = entity.TransactionType,
        TransactionDate = entity.TransactionDate,
        ForeignAmount = entity.ForeignAmount,
        MyrAmount = entity.MyrAmount,
        ExchangeRate = entity.ExchangeRate,
        FeesMyr = entity.FeesMyr,
        Notes = entity.Notes
    };

    public async Task<bool> AddForeignCurrencyTransactionAsync(
        string mineId,
        ForeignCurrencyTransaction transaction,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(mineId, out var parsedMineId)) return false;
        ValidateForeignCurrencyTransaction(transaction);

        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null) return false;

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var mine = await db.Mines
            .Include(item => item.ForeignCurrencyTransactions)
            .SingleOrDefaultAsync(item => item.Id == parsedMineId && item.UserId == profile.UserId, cancellationToken);
        if (mine is null || mine.Type != MineType.ForeignCurrency) return false;

        db.ForeignCurrencyTransactions.Add(new ForeignCurrencyTransactionEntity
        {
            UserId = profile.UserId,
            MineId = mine.Id,
            TransactionType = transaction.TransactionType,
            TransactionDate = transaction.TransactionDate,
            ForeignAmount = transaction.ForeignAmount,
            MyrAmount = transaction.MyrAmount,
            ExchangeRate = transaction.ExchangeRate,
            FeesMyr = transaction.FeesMyr,
            Notes = transaction.Notes
        });

        await db.SaveChangesAsync(cancellationToken);
        RecalculateForeignCurrencyMine(mine);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task AddForeignCurrencyTransactionsAsync(
        Guid mineId,
        IEnumerable<ForeignCurrencyTransaction> transactions,
        CancellationToken cancellationToken)
    {
        var profile = await profileService.GetCurrentAsync(cancellationToken)
            ?? throw new InvalidOperationException("Complete your miner profile before adding a foreign currency mine.");

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var mine = await db.Mines
            .Include(item => item.ForeignCurrencyTransactions)
            .SingleAsync(item => item.Id == mineId && item.UserId == profile.UserId, cancellationToken);

        foreach (var transaction in transactions)
        {
            ValidateForeignCurrencyTransaction(transaction);
            db.ForeignCurrencyTransactions.Add(new ForeignCurrencyTransactionEntity
            {
                UserId = profile.UserId,
                MineId = mine.Id,
                TransactionType = transaction.TransactionType,
                TransactionDate = transaction.TransactionDate,
                ForeignAmount = transaction.ForeignAmount,
                MyrAmount = transaction.MyrAmount,
                ExchangeRate = transaction.ExchangeRate,
                FeesMyr = transaction.FeesMyr,
                Notes = transaction.Notes
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task UpdateForeignCurrencyPurchaseAsync(
        Guid mineId,
        IEnumerable<ForeignCurrencyTransaction> transactions,
        CancellationToken cancellationToken)
    {
        var purchase = transactions
            .Where(item => item.TransactionType == ForeignCurrencyTransactionType.Purchase)
            .OrderBy(item => item.TransactionDate)
            .FirstOrDefault();
        if (purchase is null)
        {
            return;
        }

        ValidateForeignCurrencyTransaction(purchase);

        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null)
        {
            return;
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        ForeignCurrencyTransactionEntity? existingTransaction = null;

        if (Guid.TryParse(purchase.Id, out var transactionId))
        {
            existingTransaction = await db.ForeignCurrencyTransactions
                .SingleOrDefaultAsync(
                    item => item.Id == transactionId
                        && item.MineId == mineId
                        && item.UserId == profile.UserId
                        && !item.IsDeleted,
                    cancellationToken);
        }

        existingTransaction ??= await db.ForeignCurrencyTransactions
            .Where(item => item.MineId == mineId && item.UserId == profile.UserId && !item.IsDeleted)
            .OrderBy(item => item.TransactionDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingTransaction is null)
        {
            return;
        }

        existingTransaction.TransactionDate = purchase.TransactionDate;
        existingTransaction.ForeignAmount = purchase.ForeignAmount;
        existingTransaction.MyrAmount = purchase.MyrAmount;
        existingTransaction.ExchangeRate = purchase.ExchangeRate;
        existingTransaction.FeesMyr = purchase.FeesMyr;
        existingTransaction.Notes = purchase.Notes;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task RecalculateForeignCurrencySummaryAsync(
        Guid mineId,
        CancellationToken cancellationToken)
    {
        var profile = await profileService.GetCurrentAsync(cancellationToken)
            ?? throw new InvalidOperationException("Complete your miner profile before updating a foreign currency mine.");

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var mine = await db.Mines
            .Include(item => item.ForeignCurrencyTransactions)
            .SingleOrDefaultAsync(item => item.Id == mineId && item.UserId == profile.UserId, cancellationToken);
        if (mine is null)
        {
            return;
        }

        RecalculateForeignCurrencyMine(mine);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void RecalculateForeignCurrencyMine(MineEntity mine)
    {
        var transactions = mine.ForeignCurrencyTransactions;
        var foreignHeld = transactions.Sum(item => item.TransactionType == ForeignCurrencyTransactionType.Sale
            ? -item.ForeignAmount
            : item.ForeignAmount);
        var totalCost = transactions.Sum(item => item.TransactionType == ForeignCurrencyTransactionType.Sale
            ? -item.MyrAmount
            : item.MyrAmount + item.FeesMyr);
        var currentSellRate = !string.IsNullOrWhiteSpace(mine.MetadataJson)
            ? System.Text.Json.JsonSerializer.Deserialize<MineMetadata>(mine.MetadataJson)?.CurrentSellRate
            : null;

        mine.PurchaseCost = Math.Max(0, totalCost);
        if (currentSellRate is > 0)
        {
            mine.CurrentValue = Math.Round(foreignHeld / currentSellRate.Value, 2);
            mine.Growth = mine.CurrentValue - mine.PurchaseCost;
            mine.GrowthPct = mine.PurchaseCost > 0
            ? Math.Round(mine.Growth / mine.PurchaseCost * 100m, 4)
            : 0;
        }
        else
        {
            mine.CurrentValue = 0;
            mine.Growth = 0;
            mine.GrowthPct = 0;
        }
        mine.Holdings = $"{foreignHeld:N2} foreign units";
        mine.UpdatedOn = DateOnly.FromDateTime(DateTime.UtcNow);
    }

    private static void ValidateForeignCurrencyTransaction(ForeignCurrencyTransaction transaction)
    {
        if (transaction.TransactionDate == default) throw new ArgumentException("A transaction date is required.", nameof(transaction));
        if (transaction.ForeignAmount <= 0) throw new ArgumentOutOfRangeException(nameof(transaction), "Foreign amount must be greater than zero.");
        if (transaction.MyrAmount <= 0) throw new ArgumentOutOfRangeException(nameof(transaction), "MYR amount must be greater than zero.");
        if (transaction.ExchangeRate <= 0) throw new ArgumentOutOfRangeException(nameof(transaction), "Exchange rate must be greater than zero.");
        if (transaction.FeesMyr < 0) throw new ArgumentOutOfRangeException(nameof(transaction), "Fees cannot be negative.");
    }

    public async Task<bool> RecordYieldDeclarationAsync(
        string mineId,
        int effectiveYear,
        DateOnly recordDate,
        decimal ratePct,
        decimal? declaredAmount = null,
        decimal? balanceAtTime = null,
        string? notes = null,
        bool createIncomeRecord = false,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(mineId, out var parsedMineId)) return false;
        if (effectiveYear is < 1 or > 9999) throw new ArgumentOutOfRangeException(nameof(effectiveYear));
        if (recordDate == default) throw new ArgumentException("A record date is required.", nameof(recordDate));
        if (ratePct <= 0) throw new ArgumentOutOfRangeException(nameof(ratePct), "Rate percentage must be greater than zero.");
        if (declaredAmount < 0 || balanceAtTime < 0) throw new ArgumentException("Amounts cannot be negative.");
        if (createIncomeRecord && (!declaredAmount.HasValue || declaredAmount <= 0))
        {
            throw new ArgumentException("A positive declared amount is required for the matching income record.", nameof(declaredAmount));
        }

        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null) return false;

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var mine = await db.Mines
            .SingleOrDefaultAsync(item => item.Id == parsedMineId && item.UserId == profile.UserId, cancellationToken);
        if (mine is null) return false;

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            db.MineYieldHistories.Add(new MineYieldHistoryEntity
            {
                UserId = profile.UserId,
                MineId = mine.Id,
                EffectiveYear = effectiveYear,
                RecordDate = recordDate,
                RatePct = ratePct,
                DeclaredAmount = declaredAmount,
                BalanceAtTime = balanceAtTime,
                Notes = notes
            });

            if (createIncomeRecord)
            {
                db.IncomeRecords.Add(new IncomeRecordEntity
                {
                    UserId = profile.UserId,
                    Source = $"{mine.Name} rate declaration",
                    Classification = IncomeClass.PassiveMineGenerated,
                    Amount = declaredAmount!.Value,
                    CurrencyId = mine.CurrencyId,
                    Frequency = RecordFrequency.Annual,
                    MineId = mine.Id,
                    RecordDate = recordDate
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<bool> RecordYieldHistoryAsync(
        string mineId,
        int effectiveYear,
        DateOnly recordDate,
        decimal ratePct,
        decimal? declaredAmount = null,
        decimal? balanceAtTime = null,
        string? notes = null,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(mineId, out var parsedMineId)) return false;
        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null) return false;

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var history = new MineYieldHistoryEntity
        {
            UserId = profile.UserId,
            MineId = parsedMineId,
            EffectiveYear = effectiveYear,
            RecordDate = recordDate,
            RatePct = ratePct,
            DeclaredAmount = declaredAmount,
            BalanceAtTime = balanceAtTime,
            Notes = notes
        };
        db.Set<MineYieldHistoryEntity>().Add(history);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<MineYieldHistoryEntity>> GetYieldHistoriesAsync(
        string mineId,
        CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(mineId, out var parsedMineId)) return [];
        var profile = await profileService.GetCurrentAsync(cancellationToken);
        if (profile is null) return [];

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<MineYieldHistoryEntity>()
            .AsNoTracking()
            .Where(h => h.MineId == parsedMineId && h.UserId == profile.UserId)
            .OrderByDescending(h => h.EffectiveYear)
            .ThenByDescending(h => h.RecordDate)
            .ToListAsync(cancellationToken);
    }

    private static SubMine MapPosition(MinePositionEntity entity) => new()
    {
        Id = entity.Id.ToString(),
        Label = entity.Label,
        Principal = entity.Principal,
        Rate = entity.Rate,
        MaturityDate = entity.MaturityDate?.ToString("yyyy-MM-dd"),
        Quantity = entity.Quantity,
        PurchasePrice = entity.PurchasePrice
    };

    private static PositionType InferPositionType(MineType type, SubMine _) => type switch
    {
        MineType.FixedDeposit => PositionType.FixedDeposit,
        MineType.Stocks or MineType.StocksUs
            or MineType.Reit or MineType.Etf
            or MineType.UnitTrustGeneral
            or MineType.UnitTrustAsb => PositionType.StockLot,
        MineType.PropertyResidential
            or MineType.PropertyCommercial => PositionType.PropertyDetail,
        MineType.Gold => PositionType.GoldLot,
        MineType.Silver => PositionType.SilverLot,
        _ => PositionType.Other
    };

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParse(value, out var date) ? date : null;
}
