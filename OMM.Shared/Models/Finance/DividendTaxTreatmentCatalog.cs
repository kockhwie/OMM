namespace OMM.Shared.Models.Finance;

/// <summary>Stable, user-facing choices shared by Admin references and dividend component entry.</summary>
public sealed record DividendTaxTreatmentOption(string Code, string Label);

public static class DividendTaxTreatmentCatalog
{
    public static IReadOnlyList<DividendTaxTreatmentOption> TaxCategories { get; } =
    [
        new("DIVIDEND", "Company dividend"),
        new("REIT_DISTRIBUTION", "REIT distribution"),
        new("PROPERTY_COMPONENT", "Property component"),
        new("ETF_DISTRIBUTION", "ETF or fund distribution"),
        new("INTEREST_DISTRIBUTION", "Interest distribution"),
        new("OTHER", "Other distribution")
    ];

    public static IReadOnlyList<DividendTaxTreatmentOption> HolderCategories { get; } =
    [
        new("ANY", "Any holder"),
        new("INDIVIDUAL", "Individual"),
        new("CORPORATE", "Company or corporation"),
        new("TRUST", "Trust"),
        new("OTHER_ENTITY", "Other entity")
    ];

    public static IReadOnlyList<DividendTaxTreatmentOption> ResidencyOptions { get; } =
    [
        new("ANY", "Any residency status"),
        new("RESIDENT", "Tax resident"),
        new("NON_RESIDENT", "Non-resident")
    ];

    public static IReadOnlyList<DividendTaxTreatmentOption> TreatmentMethods { get; } =
    [
        new("PERCENTAGE_RATE", "Percentage rate"),
        new("EXEMPT", "Exempt"),
        new("THRESHOLD", "Rate with a threshold"),
        new("REFERENCE_ONLY", "Reference only")
    ];
}
