using OMM.Shared.Models.MasterData;

namespace OMM.Shared.Models.Finance;

/// <summary>One declared distribution event for a listed security.</summary>
public class DividendDistribution : AuditableEntity
{
    public int Id { get; set; }
    public int StockId { get; set; }
    public DateOnly? DeclarationDate { get; set; }
    public DateOnly ExDate { get; set; }
    public DateOnly? RecordDate { get; set; }
    public string? SourceName { get; set; }
    public string? SourceReference { get; set; }
    public string? SourceUrl { get; set; }
    public string Status { get; set; } = "Confirmed";
    public ICollection<DividendDistributionComponent> Components { get; set; } = new List<DividendDistributionComponent>();
}

/// <summary>
/// Gross per-share part of a distribution. Tax classification is descriptive input to
/// future effective-dated treatment; it is not a hard-coded tax calculation.
/// </summary>
public class DividendDistributionComponent
{
    public int Id { get; set; }
    public int DividendDistributionId { get; set; }
    public required string ComponentTypeCode { get; set; }
    public required string DisplayLabel { get; set; }
    public decimal GrossAmountPerShare { get; set; }
    public required string CurrencyCode { get; set; }
    public required string TaxCategoryCode { get; set; }
    public DateOnly? PaymentDate { get; set; }
    public string? SourceReference { get; set; }
    public int SortOrder { get; set; }
    public DividendDistribution DividendDistribution { get; set; } = null!;
}

/// <summary>
/// Effective-dated tax treatment reference data. A rule describes the treatment that
/// may apply; it does not calculate a member's annual personal tax liability.
/// </summary>
public class DividendTaxTreatmentRule : AuditableEntity
{
    public int Id { get; set; }
    public required string JurisdictionCode { get; set; }
    public required string TaxCategoryCode { get; set; }
    public required string HolderCategoryCode { get; set; }
    public required string ResidencyCode { get; set; }
    public required string CalculationMethodCode { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal? RatePercent { get; set; }
    public decimal? ThresholdAmount { get; set; }
    public string? ThresholdCurrencyCode { get; set; }
    /// <summary>Method-specific parameters (for example, a future band schedule), validated by the rule implementation.</summary>
    public string? RuleParametersJson { get; set; }
    public bool IsFinalTax { get; set; }
    public required string SourceReference { get; set; }
    public string? SourceUrl { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}
