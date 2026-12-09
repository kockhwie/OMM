using OMM.Admin.Services.Admin;

namespace OMM.Integration.Tests;

public sealed class BnmFxCsvImportTests
{
    [Fact]
    public void ParseCsv_imports_only_middle_rates_for_active_currencies_in_date_range()
    {
        const string csv = "date,rate_type,USD,EUR,JPY\n"
            + "2026-12-08,middle,4.1555,4.5137,0.025831\n"
            + "2026-12-08,buying,4.1525,4.5100,0.025810\n"
            + "2026-12-09,middle,4.1600,,0.025900\n"
            + "2026-12-10,middle,4.1700,4.5200,0.026000\n";
        var activeCurrencies = new HashSet<string>(["MYR", "USD", "EUR"], StringComparer.OrdinalIgnoreCase);

        var result = BnmFxCsvImportService.ParseCsv(
            csv,
            activeCurrencies,
            new DateOnly(2026, 12, 8),
            new DateOnly(2026, 12, 9));

        Assert.Empty(result.Errors);
        Assert.Equal(["JPY"], result.ExcludedCurrencies);
        Assert.Collection(
            result.Rows,
            row =>
            {
                Assert.Equal(new DateOnly(2026, 12, 8), row.RateDate);
                Assert.Equal("USD", row.CurrencyCode);
                Assert.Equal(4.1555m, row.Rate);
                Assert.False(row.AlreadyExists);
            },
            row =>
            {
                Assert.Equal(new DateOnly(2026, 12, 8), row.RateDate);
                Assert.Equal("EUR", row.CurrencyCode);
                Assert.Equal(4.5137m, row.Rate);
            },
            row =>
            {
                Assert.Equal(new DateOnly(2026, 12, 9), row.RateDate);
                Assert.Equal("USD", row.CurrencyCode);
                Assert.Equal(4.1600m, row.Rate);
            });
    }

    [Fact]
    public void ParseCsv_reports_duplicate_rates_and_nonpositive_values()
    {
        const string csv = "date,rate_type,USD\n"
            + "2026-12-08,middle,4.1555\n"
            + "2026-12-08,middle,4.2000\n"
            + "2026-12-09,middle,0\n";
        var activeCurrencies = new HashSet<string>(["MYR", "USD"], StringComparer.OrdinalIgnoreCase);

        var result = BnmFxCsvImportService.ParseCsv(
            csv,
            activeCurrencies,
            new DateOnly(2026, 12, 8),
            new DateOnly(2026, 12, 9));

        Assert.Contains(result.Errors, error => error.Contains("positive decimal rate", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.Contains("duplicate middle rate", StringComparison.Ordinal));
    }

    [Fact]
    public void ParseCsv_rejects_files_without_required_dataset_columns()
    {
        const string csv = "date,USD\n2026-12-08,4.1555\n";
        var activeCurrencies = new HashSet<string>(["MYR", "USD"], StringComparer.OrdinalIgnoreCase);

        Assert.Throws<InvalidDataException>(() => BnmFxCsvImportService.ParseCsv(
            csv,
            activeCurrencies,
            new DateOnly(2026, 12, 8),
            new DateOnly(2026, 12, 8)));
    }
}
