namespace OMM.Public.Data.Entities;

/// <summary>Member-owned record of an actual distribution received for a listed stock.</summary>
public class DividendReceiptEntity : UserOwnedEntity
{
    public int StockId { get; set; }
    public int? DividendDistributionId { get; set; }
    public DateOnly? ExDate { get; set; }
    public DateOnly? RecordDate { get; set; }
    public DateOnly PaymentDate { get; set; }
    public decimal SharesAtRecordDate { get; set; }
    public required string CurrencyCode { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal TaxWithheldAmount { get; set; }
    public decimal NetAmount { get; set; }
    public string? Notes { get; set; }
    public ICollection<DividendReceiptComponentEntity> Components { get; set; } = new List<DividendReceiptComponentEntity>();
}

/// <summary>
/// A member's actual gross, tax withheld, and net amounts for one distribution component.
/// The optional rule snapshot preserves the treatment the member recorded at receipt time.
/// </summary>
public class DividendReceiptComponentEntity : UserOwnedEntity
{
    public Guid DividendReceiptId { get; set; }
    public int? DividendDistributionComponentId { get; set; }
    public int? DividendTaxTreatmentRuleId { get; set; }
    public required string ComponentTypeCode { get; set; }
    public required string DisplayLabel { get; set; }
    public required string TaxCategoryCode { get; set; }
    public decimal GrossAmountPerShare { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal TaxWithheldAmount { get; set; }
    public decimal NetAmount { get; set; }
    public required string CurrencyCode { get; set; }
    public string? AppliedMethodCode { get; set; }
    public decimal? AppliedRatePercent { get; set; }
    public string? AppliedTaxRuleSnapshotJson { get; set; }
    public int SortOrder { get; set; }
    public DividendReceiptEntity? Receipt { get; set; }
}
