using System.Globalization;
using OMM.Shared.Models.MasterData;

namespace OMM.Shared.Imports;

public static class StockCatalogImportProcessor
{
    public static StockCatalogImportPreview CreatePreview(
        StockCatalogCsvParseResult parseResult,
        StockCatalogImportMode mode,
        StockCatalogImportReferenceData references,
        int? reconcileMarketId = null,
        DateOnly? asOfDate = null)
    {
        var previewRows = new List<StockCatalogImportPreviewItem>();
        var presentStockIds = new HashSet<int>();
        var claimedStockIds = new HashSet<int>();
        var duplicateInputKeys = parseResult.Rows
            .GroupBy(row => InputIdentity(row), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seenPredecessors = new HashSet<int>();

        foreach (var parseError in parseResult.Errors)
        {
            previewRows.Add(new StockCatalogImportPreviewItem(
                0,
                "",
                StockCatalogImportAction.Error,
                null,
                null,
                null,
                [parseError],
                []));
        }

        if (mode == StockCatalogImportMode.FullReconcile
            && (!reconcileMarketId.HasValue || references.Markets.All(market => market.Id != reconcileMarketId.Value)))
        {
            previewRows.Add(ErrorRow(0, "", "Full reconcile requires one valid market scope."));
        }

        foreach (var row in parseResult.Rows)
        {
            var errors = row.ParseErrors?.ToList() ?? [];
            var warnings = new List<string>();
            if (duplicateInputKeys.Contains(InputIdentity(row)))
            {
                errors.Add("The CSV contains more than one row for this market and symbol.");
            }

            var prepared = Prepare(row, references, errors, warnings);
            if (prepared is null)
            {
                previewRows.Add(CreateError(row, errors, warnings));
                continue;
            }
            if (prepared.PricePerShare.HasValue)
            {
                warnings.Add($"A shared price observation of {prepared.PricePerShare.Value.ToString(CultureInfo.InvariantCulture)} {prepared.CurrencyCode} will be added for {prepared.PriceAsOfDate:yyyy-MM-dd}.");
            }

            if (mode == StockCatalogImportMode.FullReconcile && prepared.MarketId != reconcileMarketId)
            {
                errors.Add("Every row in a full reconcile file must belong to the selected market scope.");
            }

            var stockId = ParseOptionalId(row.StockId, "StockId", row.RowNumber, errors);
            var predecessorId = ParseOptionalId(row.PredecessorStockId, "PredecessorStockId", row.RowNumber, errors);
            if (stockId.HasValue && predecessorId.HasValue)
            {
                errors.Add("StockId and PredecessorStockId cannot both be supplied.");
            }

            if (predecessorId.HasValue && !seenPredecessors.Add(predecessorId.Value))
            {
                errors.Add("Only one successor row may refer to a predecessor in a single import.");
            }

            if (errors.Count > 0)
            {
                previewRows.Add(CreateError(row, errors, warnings, prepared));
                continue;
            }

            if (predecessorId.HasValue)
            {
                var predecessor = references.Stocks.SingleOrDefault(stock => stock.Id == predecessorId.Value);
                if (predecessor is null || !predecessor.IsActive || predecessor.IsDeleted || predecessor.SuccessorStockId.HasValue)
                {
                    errors.Add("PredecessorStockId must identify an active listing without an existing successor.");
                }
                else if (row.ListingEffectiveFrom is null || prepared.ListingEffectiveFrom is null)
                {
                    errors.Add("A successor listing requires ListingEffectiveFrom.");
                }
                else if (predecessor.ListingEffectiveFrom.HasValue && prepared.ListingEffectiveFrom <= predecessor.ListingEffectiveFrom)
                {
                    errors.Add("The successor effective date must be after the predecessor's effective date.");
                }
                else if (string.IsNullOrWhiteSpace(prepared.ListingChangeNote))
                {
                    errors.Add("A successor listing requires ListingChangeNote.");
                }
                else if (!HasVersionDefiningChange(predecessor, prepared))
                {
                    errors.Add("The successor row does not contain a version-defining identity change.");
                }
                else if (references.Stocks.Any(stock => stock.IsActive
                    && !stock.IsDeleted
                    && stock.Id != predecessor.Id
                    && stock.MarketId == prepared.MarketId
                    && NormalizeSymbol(stock.StockCode) == NormalizeSymbol(prepared.StockCode)))
                {
                    errors.Add("Another active listing already uses this market and symbol.");
                }

                if (errors.Count > 0)
                {
                    previewRows.Add(CreateError(row, errors, warnings, prepared, predecessorId));
                    continue;
                }

                if (!claimedStockIds.Add(predecessorId.Value))
                {
                    previewRows.Add(ErrorRow(row.RowNumber, prepared.StockCode, "More than one CSV row resolves to the same catalogue listing.", predecessorId.Value, prepared));
                    continue;
                }

                presentStockIds.Add(predecessorId.Value);
                previewRows.Add(new StockCatalogImportPreviewItem(
                    row.RowNumber,
                    prepared.StockCode,
                    StockCatalogImportAction.CreateSuccessor,
                    null,
                    predecessorId,
                    prepared,
                    [],
                    warnings));
                continue;
            }

            var matchedStock = ResolveExisting(prepared, stockId, references, errors, warnings);
            if (errors.Count > 0)
            {
                previewRows.Add(CreateError(row, errors, warnings, prepared, matchedStock?.Id));
                continue;
            }

            if (matchedStock is null)
            {
                previewRows.Add(new StockCatalogImportPreviewItem(
                    row.RowNumber,
                    prepared.StockCode,
                    StockCatalogImportAction.Insert,
                    null,
                    null,
                    prepared,
                    [],
                    warnings));
                continue;
            }

            presentStockIds.Add(matchedStock.Id);
            if (mode == StockCatalogImportMode.Append)
            {
                warnings.Add("Append mode leaves existing listing fields unchanged.");
                previewRows.Add(new StockCatalogImportPreviewItem(
                    row.RowNumber,
                    prepared.StockCode,
                    StockCatalogImportAction.Unchanged,
                    matchedStock.Id,
                    null,
                    prepared,
                    [],
                    warnings));
                continue;
            }

            if (HasVersionDefiningChange(matchedStock, prepared))
            {
                previewRows.Add(ErrorRow(row.RowNumber, prepared.StockCode, "This row changes listing identity. Add a separate successor row with PredecessorStockId and a change note.", matchedStock.Id, prepared));
                continue;
            }

            var action = HasListingChanges(matchedStock, prepared, references)
                ? StockCatalogImportAction.Update
                : StockCatalogImportAction.Unchanged;
            previewRows.Add(new StockCatalogImportPreviewItem(
                row.RowNumber,
                prepared.StockCode,
                action,
                matchedStock.Id,
                null,
                prepared,
                [],
                warnings));
        }

        if (mode == StockCatalogImportMode.FullReconcile && reconcileMarketId.HasValue)
        {
            foreach (var stock in references.Stocks
                .Where(stock => stock.IsActive && !stock.IsDeleted && stock.MarketId == reconcileMarketId.Value)
                .Where(stock => !presentStockIds.Contains(stock.Id))
                .OrderBy(stock => stock.StockCode, StringComparer.OrdinalIgnoreCase))
            {
                if (stock.ListingEffectiveFrom.HasValue && asOfDate.HasValue && asOfDate <= stock.ListingEffectiveFrom)
                {
                    previewRows.Add(ErrorRow(
                        0,
                        stock.StockCode,
                        $"Listing {stock.StockCode} cannot be deactivated on or before its effective-from date.",
                        stock.Id));
                    continue;
                }

                previewRows.Add(new StockCatalogImportPreviewItem(
                    0,
                    stock.StockCode,
                    StockCatalogImportAction.Deactivate,
                    stock.Id,
                    null,
                    null,
                    [],
                    ["This active listing is absent from the full reconcile file and will be deactivated."]));
            }
        }

        return new StockCatalogImportPreview(mode, reconcileMarketId, asOfDate, previewRows);
    }

    private static PreparedStockCatalogListing? Prepare(
        StockCatalogImportRow row,
        StockCatalogImportReferenceData references,
        List<string> errors,
        List<string> warnings)
    {
        var stockCode = TrimToNull(row.Symbol);
        var shortName = TrimToNull(row.ShortNameEn);
        if (stockCode is null)
        {
            errors.Add("Symbol is required.");
        }
        if (shortName is null)
        {
            errors.Add("ShortName_EN is required.");
        }

        var countryCode = TrimToNull(row.CountryCode);
        var exchangeCode = TrimToNull(row.ExchangeCode);
        var marketCode = TrimToNull(row.MarketCode);
        var countries = references.Countries.Where(item => Equal(item.CountryCode, countryCode)).ToArray();
        var country = countries.Length == 1 ? countries[0] : null;
        if (country is null)
        {
            errors.Add($"CountryCode '{countryCode ?? ""}' does not identify one supported country.");
        }

        var exchanges = country is null
            ? []
            : references.Exchanges.Where(item => item.CountryId == country.Id && Equal(item.ExchangeCode, exchangeCode)).ToArray();
        var exchange = exchanges.Length == 1 ? exchanges[0] : null;
        if (exchange is null)
        {
            errors.Add($"ExchangeCode '{exchangeCode ?? ""}' is not uniquely available in the selected country.");
        }

        var markets = exchange is null
            ? []
            : references.Markets.Where(item => item.ExchangeId == exchange.Id && Equal(item.MarketCode, marketCode)).ToArray();
        var market = markets.Length == 1 ? markets[0] : null;
        if (market is null)
        {
            errors.Add($"MarketCode '{marketCode ?? ""}' is not uniquely available in the selected exchange.");
        }

        var currencyCode = TrimToNull(row.CurrencyCode)?.ToUpperInvariant();
        var currencyExists = currencyCode is not null
            && references.Currencies.Any(item => item.IsActive && Equal(item.Code, currencyCode));
        if (!currencyExists)
        {
            errors.Add($"CurrencyCode '{currencyCode ?? ""}' is not an active currency.");
        }

        if (!Enum.TryParse<StockSecurityType>(NormalizeSecurityType(row.SecurityType), true, out var securityType)
            || securityType == StockSecurityType.Unclassified
            || !Enum.IsDefined(securityType))
        {
            errors.Add($"SecurityType '{row.SecurityType ?? ""}' is not supported.");
        }

        var sectorCode = TrimToNull(row.SectorCode);
        var subSectorCode = TrimToNull(row.SubSectorCode);
        int? sectorId = null;
        int? subSectorId = null;
        if (sectorCode is not null)
        {
            var sectors = country is null
                ? []
                : references.Sectors.Where(item => item.CountryId == country.Id && Equal(item.SectorCode, sectorCode)).ToArray();
            if (sectors.Length != 1)
            {
                errors.Add($"SectorCode '{sectorCode}' is not uniquely available in the selected country.");
            }
            else
            {
                sectorId = sectors[0].Id;
            }
        }
        if (subSectorCode is not null)
        {
            var subSectors = sectorId.HasValue
                ? references.SubSectors.Where(item => item.SectorId == sectorId.Value && Equal(item.SubSectorCode, subSectorCode)).ToArray()
                : [];
            if (subSectors.Length != 1)
            {
                errors.Add($"SubSectorCode '{subSectorCode}' does not belong to the selected sector.");
            }
            else
            {
                subSectorId = subSectors[0].Id;
            }
        }

        var isActive = ParseBoolean(row.IsActive, errors);
        var listingEffectiveFrom = ParseDate(row.ListingEffectiveFrom, "ListingEffectiveFrom", errors);
        var listingEndedOn = ParseDate(row.ListingEndedOn, "ListingEndedOn", errors);
        var warrantExpiryDate = ParseDate(row.WarrantExpiryDate, "WarrantExpiryDate", errors);
        var warrantExercisePrice = ParseDecimal(row.WarrantExercisePrice, "WarrantExercisePrice", errors);
        var warrantConversionRatio = ParseDecimal(row.WarrantConversionRatio, "WarrantConversionRatio", errors);
        var priceAsOfDate = ParseDate(row.PriceAsOfDate, "PriceAsOfDate", errors);
        var pricePerShare = ParseDecimal(row.Price, "Price", errors);
        if (priceAsOfDate.HasValue != pricePerShare.HasValue)
        {
            errors.Add("PriceAsOfDate and Price must be supplied together.");
        }
        if (pricePerShare.HasValue
            && (pricePerShare <= 0m
                || pricePerShare > 999999999999.999999m
                || decimal.Round(pricePerShare.Value, 6) != pricePerShare.Value))
        {
            errors.Add("Price must be greater than zero and have no more than 12 integer digits and 6 decimal places.");
        }
        int? underlyingStockId = null;

        if (securityType == StockSecurityType.BursaListedWarrant)
        {
            if (country is null || !Equal(country.CountryCode, "MY"))
            {
                errors.Add("BursaListedWarrant rows must belong to Malaysia.");
            }
            if (TrimToNull(row.WarrantUnderlyingSymbol) is not { } underlyingSymbol)
            {
                errors.Add("WarrantUnderlyingSymbol is required for a warrant.");
            }
            else
            {
                var underlyingMarketCode = TrimToNull(row.WarrantUnderlyingMarketCode);
                var candidateStocks = references.Stocks
                    .Where(stock => stock.IsActive && !stock.IsDeleted && NormalizeSymbol(stock.StockCode) == NormalizeSymbol(underlyingSymbol))
                    .Where(stock => country is not null && references.Markets.Any(candidateMarket =>
                        candidateMarket.Id == stock.MarketId
                        && (underlyingMarketCode is null || Equal(candidateMarket.MarketCode, underlyingMarketCode))
                        && references.Exchanges.Any(candidateExchange => candidateExchange.Id == candidateMarket.ExchangeId && candidateExchange.CountryId == country.Id)))
                    .Select(stock => stock.Id)
                    .Distinct()
                    .ToArray();
                if (candidateStocks.Length != 1)
                {
                    errors.Add("Warrant underlying symbol must resolve to one active listing in the selected country; provide WarrantUnderlyingMarketCode if it is ambiguous.");
                }
                else
                {
                    underlyingStockId = candidateStocks[0];
                }
            }

            if (!warrantExpiryDate.HasValue || warrantExercisePrice is not > 0m || warrantConversionRatio is not > 0m)
            {
                errors.Add("Warrants require an expiry date and positive exercise price and conversion ratio.");
            }
        }
        else if (TrimToNull(row.WarrantUnderlyingSymbol) is not null
            || TrimToNull(row.WarrantExpiryDate) is not null
            || TrimToNull(row.WarrantExercisePrice) is not null
            || TrimToNull(row.WarrantConversionRatio) is not null)
        {
            errors.Add("Warrant-only fields may only be supplied for BursaListedWarrant rows.");
        }

        var aliases = (row.Aliases ?? string.Empty)
            .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (aliases.Any(alias => alias.Length > 200))
        {
            errors.Add("Each alias must be 200 characters or fewer.");
        }

        var isinCode = TrimToNull(row.IsinCode);
        if (!isActive && (!listingEndedOn.HasValue || string.IsNullOrWhiteSpace(row.ListingChangeNote)))
        {
            errors.Add("Inactive listings require ListingEndedOn and ListingChangeNote.");
        }
        if (isActive && listingEndedOn.HasValue)
        {
            errors.Add("Active listings cannot have ListingEndedOn; leave it blank.");
        }
        if (listingEffectiveFrom.HasValue && listingEndedOn.HasValue && listingEndedOn <= listingEffectiveFrom)
        {
            errors.Add("ListingEndedOn must be after ListingEffectiveFrom.");
        }
        if (priceAsOfDate.HasValue && listingEffectiveFrom.HasValue && priceAsOfDate < listingEffectiveFrom)
        {
            errors.Add("PriceAsOfDate cannot be before ListingEffectiveFrom.");
        }
        if (priceAsOfDate.HasValue && listingEndedOn.HasValue && priceAsOfDate > listingEndedOn)
        {
            errors.Add("PriceAsOfDate cannot be after ListingEndedOn.");
        }
        if (isinCode is null)
        {
            warnings.Add("ISIN is blank; verify that the listing identity is still unambiguous.");
        }

        if (errors.Count > 0 || stockCode is null || shortName is null || market is null || currencyCode is null)
        {
            return null;
        }

        return new PreparedStockCatalogListing(
            NormalizeSymbol(stockCode),
            shortName,
            TrimToNull(row.LegalNameEn),
            TrimToNull(row.LegalNameZhTw),
            TrimToNull(row.LegalNameZhCn),
            isinCode,
            TrimToNull(row.RicCode),
            TrimToNull(row.YahooSymbol),
            market.Id,
            securityType,
            sectorId,
            subSectorId,
            currencyCode,
            isActive,
            aliases,
            listingEffectiveFrom,
            listingEndedOn,
            TrimToNull(row.ListingChangeNote),
            underlyingStockId,
            warrantExpiryDate,
            warrantExercisePrice,
            warrantConversionRatio,
            priceAsOfDate,
            pricePerShare);
    }

    private static Stock? ResolveExisting(
        PreparedStockCatalogListing listing,
        int? stockId,
        StockCatalogImportReferenceData references,
        List<string> errors,
        List<string> warnings)
    {
        if (stockId.HasValue)
        {
            var byId = references.Stocks.SingleOrDefault(stock => stock.Id == stockId.Value);
            if (byId is null)
            {
                errors.Add($"StockId '{stockId.Value}' does not identify an existing listing.");
                return null;
            }
            if (byId.MarketId != listing.MarketId || NormalizeSymbol(byId.StockCode) != NormalizeSymbol(listing.StockCode))
            {
                errors.Add("StockId does not match the row's market and symbol. Use PredecessorStockId for a listing version change.");
                return null;
            }
            if (!byId.IsActive)
            {
                errors.Add("StockId identifies an inactive history row. Do not upsert a superseded listing.");
                return null;
            }
            return byId;
        }

        var sameIdentity = references.Stocks
            .Where(stock => !stock.IsDeleted
                && stock.MarketId == listing.MarketId
                && NormalizeSymbol(stock.StockCode) == NormalizeSymbol(listing.StockCode))
            .ToArray();
        var activeMatches = sameIdentity.Where(stock => stock.IsActive).ToArray();
        if (activeMatches.Length > 1)
        {
            errors.Add("More than one active catalogue row matches this market and symbol; resolve the duplicate before importing.");
            return null;
        }
        if (activeMatches.Length == 1)
        {
            return activeMatches[0];
        }

        var aliasMatches = references.Stocks
            .Where(stock => stock.IsActive
                && !stock.IsDeleted
                && stock.MarketId == listing.MarketId
                && references.AliasesByStockId.GetValueOrDefault(stock.Id, [])
                    .Any(alias => NormalizeSymbol(alias) == NormalizeSymbol(listing.StockCode)))
            .ToArray();
        if (aliasMatches.Length > 1)
        {
            errors.Add("The symbol matches aliases on multiple active listings in this market; specify StockId or resolve the ambiguity before importing.");
            return null;
        }
        if (aliasMatches.Length == 1)
        {
            warnings.Add($"The symbol matched an alias for active listing {aliasMatches[0].StockCode}; identity changes require an explicit successor row.");
            return aliasMatches[0];
        }

        if (sameIdentity.Length > 0)
        {
            errors.Add("The symbol only matches inactive listing history. Use an explicit reviewed successor instead of overwriting history.");
            return null;
        }

        if (!string.IsNullOrWhiteSpace(listing.IsinCode))
        {
            var isinMatches = references.Stocks
                .Where(stock => stock.IsActive && !stock.IsDeleted && Equal(stock.IsinCode, listing.IsinCode))
                .ToArray();
            if (isinMatches.Length > 1)
            {
                errors.Add("ISIN matches multiple active listings; automatic resolution is ambiguous.");
            }
            else if (isinMatches.Length == 1)
            {
                warnings.Add($"ISIN also appears on active listing {isinMatches[0].StockCode} in market #{isinMatches[0].MarketId}; it was not used as an automatic match.");
            }
        }

        return null;
    }

    private static bool HasVersionDefiningChange(Stock existing, PreparedStockCatalogListing listing) =>
        existing.MarketId != listing.MarketId
        || !Equal(existing.Currency, listing.CurrencyCode)
        || existing.SecurityType != listing.SecurityType
        || !Equal(existing.StockCode, listing.StockCode)
        || !Equal(existing.LegalName_EN, listing.LegalNameEn)
        || !Equal(existing.LegalName_ZH_TW, listing.LegalNameZhTw)
        || !Equal(existing.LegalName_ZH_CN, listing.LegalNameZhCn)
        || !Equal(existing.IsinCode, listing.IsinCode)
        || !Equal(existing.RicCode, listing.RicCode)
        || !Equal(existing.YahooSymbol, listing.YahooSymbol)
        || existing.WarrantUnderlyingStockId != listing.WarrantUnderlyingStockId
        || existing.WarrantExpiryDate != listing.WarrantExpiryDate
        || existing.WarrantExercisePrice != listing.WarrantExercisePrice
        || existing.WarrantConversionRatio != listing.WarrantConversionRatio;

    private static bool HasListingChanges(
        Stock existing,
        PreparedStockCatalogListing listing,
        StockCatalogImportReferenceData references) =>
        existing.SecurityType != listing.SecurityType
        || existing.MarketId != listing.MarketId
        || existing.SectorId != listing.SectorId
        || existing.SubSectorId != listing.SubSectorId
        || !Equal(existing.StockCode, listing.StockCode)
        || !Equal(existing.ShortName_EN, listing.ShortNameEn)
        || !Equal(existing.LegalName_EN, listing.LegalNameEn)
        || !Equal(existing.LegalName_ZH_TW, listing.LegalNameZhTw)
        || !Equal(existing.LegalName_ZH_CN, listing.LegalNameZhCn)
        || !Equal(existing.IsinCode, listing.IsinCode)
        || !Equal(existing.RicCode, listing.RicCode)
        || !Equal(existing.YahooSymbol, listing.YahooSymbol)
        || !Equal(existing.Currency, listing.CurrencyCode)
        || existing.IsActive != listing.IsActive
        || existing.ListingEffectiveFrom != listing.ListingEffectiveFrom
        || existing.ListingEndedOn != listing.ListingEndedOn
        || !Equal(existing.ListingChangeNote, listing.ListingChangeNote)
        || existing.WarrantUnderlyingStockId != listing.WarrantUnderlyingStockId
        || existing.WarrantExpiryDate != listing.WarrantExpiryDate
        || existing.WarrantExercisePrice != listing.WarrantExercisePrice
        || existing.WarrantConversionRatio != listing.WarrantConversionRatio
        || !references.AliasesByStockId.GetValueOrDefault(existing.Id, []).OrderBy(alias => alias, StringComparer.OrdinalIgnoreCase)
            .SequenceEqual(listing.Aliases.OrderBy(alias => alias, StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);

    private static StockCatalogImportPreviewItem CreateError(
        StockCatalogImportRow row,
        IReadOnlyList<string> errors,
        IReadOnlyList<string> warnings,
        PreparedStockCatalogListing? listing = null,
        int? relatedStockId = null) =>
        new(row.RowNumber, row.Symbol?.Trim() ?? "", StockCatalogImportAction.Error, relatedStockId, null, listing, errors, warnings);

    private static StockCatalogImportPreviewItem ErrorRow(
        int rowNumber,
        string symbol,
        string error,
        int? stockId = null,
        PreparedStockCatalogListing? listing = null) =>
        new(rowNumber, symbol, StockCatalogImportAction.Error, stockId, null, listing, [error], []);

    private static int? ParseOptionalId(string? value, string field, int rowNumber, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0)
        {
            return id;
        }
        errors.Add($"Line {rowNumber}: {field} must be a positive integer.");
        return null;
    }

    private static bool ParseBoolean(string? value, List<string> errors)
    {
        if (bool.TryParse(value, out var parsed))
        {
            return parsed;
        }
        if (value is "1" or "0")
        {
            return value == "1";
        }
        errors.Add("IsActive must be true or false.");
        return false;
    }

    private static DateOnly? ParseDate(string? value, string field, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        if (DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return parsed;
        }
        errors.Add($"{field} must use YYYY-MM-DD format.");
        return null;
    }

    private static decimal? ParseDecimal(string? value, string field, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed;
        }
        errors.Add($"{field} must be a decimal number using '.' as the decimal separator.");
        return null;
    }

    private static string? TrimToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static string NormalizeSecurityType(string? value) => (value ?? string.Empty).Trim()
        .Replace(" ", "", StringComparison.Ordinal)
        .Replace("-", "", StringComparison.Ordinal)
        .Replace("_", "", StringComparison.Ordinal);

    private static string InputIdentity(StockCatalogImportRow row) =>
        $"{NormalizeSymbol(row.CountryCode)}|{NormalizeSymbol(row.ExchangeCode)}|{NormalizeSymbol(row.MarketCode)}|{NormalizeSymbol(row.Symbol)}";

    private static string NormalizeSymbol(string? value) => new(
        [.. (value ?? string.Empty)
            .Where(character => !char.IsWhiteSpace(character))
            .Select(char.ToUpperInvariant)]);

    private static bool Equal(string? left, string? right) =>
        string.Equals(left?.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);
}
