namespace OMM.Shared.Models.MasterData;

/// <summary>
/// Alternate searchable label for one canonical listed security. It does not represent
/// a separate listing or replace inactive Stock versions used for listing history.
/// </summary>
public class StockAlias : AuditableEntity
{
    public int Id { get; set; }
    public int StockId { get; set; }
    public required string AliasText { get; set; }
    public string AliasType { get; set; } = "AlternateName";
    public string? LanguageCode { get; set; }
    public string? Source { get; set; }
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public Stock Stock { get; set; } = null!;
}
