namespace OMM.Public.Models;

public class DashboardSummary
{
    public bool HasMixedCurrencies { get; set; }
    public bool HasUnavailableConversions { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal TotalMines { get; set; }
    public decimal TotalBurdens { get; set; }
    public decimal NetWealth { get; set; }
    public decimal PassiveIncomeMonthly { get; set; }
    public decimal ActiveIncomeMonthly { get; set; }
    public decimal RecurringExpensesMonthly { get; set; }
    public decimal FreedomRatio { get; set; }
    public decimal TotalGrowth { get; set; }
    public decimal TotalGrowthPct { get; set; }
}
