using OMM.Shared.Models.MasterData;

namespace OMM.Shared.Models.Finance;

/// <summary>Admin-maintained exchange rate; Rate means ToCurrency units for one FromCurrency unit.</summary>
public class FxRateEntity : AuditableEntity
{
    public int Id { get; set; }
    public required string FromCurrencyCode { get; set; }
    public required string ToCurrencyCode { get; set; }
    public decimal Rate { get; set; }
    public DateOnly RateDate { get; set; }
    public required string SourceReference { get; set; }
    public string? SourceUrl { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}