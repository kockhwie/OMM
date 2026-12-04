namespace OMM.Shared.Models.MasterData;

public sealed class StockPriceObservation : AuditableEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int StockId { get; set; }
    public DateOnly AsOfDate { get; set; }
    public decimal PricePerShare { get; set; }
    public required string CurrencyCode { get; set; }
    public required string SourceReference { get; set; }
    public Guid? CatalogImportBatchId { get; set; }
}
