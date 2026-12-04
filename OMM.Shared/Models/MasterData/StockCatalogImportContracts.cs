namespace OMM.Shared.Models.MasterData;

public enum StockCatalogImportMode
{
    Append,
    Upsert,
    FullReconcile
}

public enum StockCatalogImportAction
{
    Insert,
    Update,
    Unchanged,
    CreateSuccessor,
    Deactivate,
    Error
}

public sealed record StockCatalogImportRow(
    int RowNumber,
    string? StockId,
    string? PredecessorStockId,
    string? CountryCode,
    string? ExchangeCode,
    string? MarketCode,
    string? Symbol,
    string? SecurityType,
    string? ShortNameEn,
    string? LegalNameEn,
    string? LegalNameZhTw,
    string? LegalNameZhCn,
    string? CurrencyCode,
    string? SectorCode,
    string? SubSectorCode,
    string? IsinCode,
    string? RicCode,
    string? YahooSymbol,
    string? IsActive,
    string? Aliases,
    string? ListingEffectiveFrom,
    string? ListingEndedOn,
    string? ListingChangeNote,
    string? WarrantUnderlyingSymbol,
    string? WarrantUnderlyingMarketCode,
    string? WarrantExpiryDate,
    string? WarrantExercisePrice,
    string? WarrantConversionRatio,
    string? PriceAsOfDate,
    string? Price,
    IReadOnlyList<string>? ParseErrors = null);

public sealed record PreparedStockCatalogListing(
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
    string CurrencyCode,
    bool IsActive,
    IReadOnlyList<string> Aliases,
    DateOnly? ListingEffectiveFrom,
    DateOnly? ListingEndedOn,
    string? ListingChangeNote,
    int? WarrantUnderlyingStockId,
    DateOnly? WarrantExpiryDate,
    decimal? WarrantExercisePrice,
    decimal? WarrantConversionRatio,
    DateOnly? PriceAsOfDate,
    decimal? PricePerShare);

public sealed record StockCatalogImportReferenceData(
    IReadOnlyList<Country> Countries,
    IReadOnlyList<Exchange> Exchanges,
    IReadOnlyList<Market> Markets,
    IReadOnlyList<Currency> Currencies,
    IReadOnlyList<Sector> Sectors,
    IReadOnlyList<SubSector> SubSectors,
    IReadOnlyList<Stock> Stocks,
    IReadOnlyDictionary<int, IReadOnlyList<string>> AliasesByStockId);

public sealed record StockCatalogImportPreviewItem(
    int RowNumber,
    string Symbol,
    StockCatalogImportAction Action,
    int? StockId,
    int? PredecessorStockId,
    PreparedStockCatalogListing? Listing,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed record StockCatalogImportPreview(
    StockCatalogImportMode Mode,
    int? ReconcileMarketId,
    DateOnly? AsOfDate,
    IReadOnlyList<StockCatalogImportPreviewItem> Rows)
{
    public int InsertCount => Rows.Count(row => row.Action == StockCatalogImportAction.Insert);
    public int UpdateCount => Rows.Count(row => row.Action == StockCatalogImportAction.Update);
    public int UnchangedCount => Rows.Count(row => row.Action == StockCatalogImportAction.Unchanged);
    public int SuccessorCount => Rows.Count(row => row.Action == StockCatalogImportAction.CreateSuccessor);
    public int DeactivateCount => Rows.Count(row => row.Action == StockCatalogImportAction.Deactivate);
    public int ErrorCount => Rows.Count(row => row.Action == StockCatalogImportAction.Error);
    public bool CanApply => ErrorCount == 0 && Rows.Count > 0;
}

public sealed record StockCatalogCsvParseResult(
    IReadOnlyList<StockCatalogImportRow> Rows,
    IReadOnlyList<string> Errors);
