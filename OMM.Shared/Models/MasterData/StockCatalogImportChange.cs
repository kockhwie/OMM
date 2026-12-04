namespace OMM.Shared.Models.MasterData;

public sealed class StockCatalogImportChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BatchId { get; set; }
    public int StockId { get; set; }
    public required string Action { get; set; }
    public string? BeforeSnapshotJson { get; set; }
    public required string AfterSnapshotJson { get; set; }
    public StockCatalogImportBatch Batch { get; set; } = null!;
    public Stock Stock { get; set; } = null!;
}
