namespace OMM.Shared.Models.MasterData;

public sealed class StockCatalogImportBatch : AuditableEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string FileName { get; set; }
    public required string FileSha256 { get; set; }
    public required string SourceReference { get; set; }
    public DateOnly? AsOfDate { get; set; }
    public StockCatalogImportMode Mode { get; set; }
    public int? ReconcileMarketId { get; set; }
    public int InsertedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int SuccessorCount { get; set; }
    public int DeactivatedCount { get; set; }
    public DateTimeOffset? ReversedAt { get; set; }
    public string? ReversedByUserId { get; set; }
    public string? ReversalNote { get; set; }
    public ICollection<StockCatalogImportChange> Changes { get; set; } = [];
}
