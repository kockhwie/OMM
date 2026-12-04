namespace OMM.Public.Data.Entities;

public enum StockHoldingValuationAction
{
    PriceOverride,
    ResetToSharedReference
}

public sealed class StockHoldingValuationEntity : UserOwnedEntity
{
    public required Guid MineId { get; set; }
    public StockHoldingValuationAction Action { get; set; }
    public DateOnly ValuationDate { get; set; }
    public decimal? PricePerShare { get; set; }
    public required string NativeCurrencyCode { get; set; }
    public string? SourceReference { get; set; }
    public Guid? ReplacesValuationId { get; set; }
    public DateTimeOffset? VoidedAt { get; set; }
    public string? VoidReason { get; set; }
}
