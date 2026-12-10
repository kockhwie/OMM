namespace OMM.Integration.Tests;

public sealed class DividendCalculatorFeatureTests
{
    [Fact]
    public void Calculator_KeepsQuickAndAdvancedModesAndStockPicker()
    {
        var source = ReadRepositoryFile("OMM.Public", "Components", "Shared", "Tools", "CalculatorDividend.razor");

        Assert.Contains("Quick Calculate", source, StringComparison.Ordinal);
        Assert.Contains("Advanced Mode Calculate", source, StringComparison.Ordinal);
        Assert.Contains("StockSearchPicker", source, StringComparison.Ordinal);
        Assert.Contains("[Parameter] public string UserCurrency", source, StringComparison.Ordinal);
        Assert.Contains("[Parameter] public string CurrencySymbol", source, StringComparison.Ordinal);
    }

    private static string ReadRepositoryFile(params string[] relativeParts)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine([directory.FullName, .. relativeParts]);
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository source file for the dividend calculator regression test.");
    }
}
