using OMM.Public.Data.Entities;
using OMM.Public.Models;

namespace OMM.Public.Services;

public sealed class DashboardQueryService(
    DatabaseMineService mineService,
    MemberRecordService recordService,
    IMinerProfileService profileService,
    INotificationService notificationService,
    PortfolioCurrencyDisplayService currencyDisplayService)
{
    public async Task<DashboardSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var profile = await profileService.GetCurrentAsync(cancellationToken);
        var mines = await mineService.GetMinesAsync(cancellationToken);
        var burdens = await recordService.GetBurdensAsync(cancellationToken);
        var income = await recordService.GetIncomeRecordsAsync(cancellationToken);
        var expenses = await recordService.GetExpensesAsync(cancellationToken);
        var goals = await recordService.GetGoalsAsync(cancellationToken);
        await notificationService.GenerateAsync(cancellationToken);
        var notifications = await notificationService.GetAsync(cancellationToken);

        var reportingCurrency = profile?.CurrencyCode ?? string.Empty;
        DashboardSummary summary;
        if (string.IsNullOrWhiteSpace(reportingCurrency))
        {
            var currencies = mines.Select(item => item.Currency)
                .Concat(burdens.Select(item => item.Currency))
                .Concat(income.Select(item => item.Currency))
                .Concat(expenses.Select(item => item.Currency))
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var comparable = currencies.Count <= 1;
            var currency = currencies.SingleOrDefault() ?? string.Empty;
            if (comparable && !string.IsNullOrWhiteSpace(currency))
            {
                await PopulateCurrencyDisplaysAsync(mines, burdens, income, expenses, currency, cancellationToken);
                summary = CalculateProfileCurrencySummary(mines, burdens, income, expenses, currency);
            }
            else
            {
                summary = CalculateSummary(mines, burdens, income, expenses, comparable, currency);
            }
        }
        else
        {
            await PopulateCurrencyDisplaysAsync(mines, burdens, income, expenses, reportingCurrency, cancellationToken);
            summary = CalculateProfileCurrencySummary(mines, burdens, income, expenses, reportingCurrency);
        }

        return new DashboardSnapshot
        {
            Profile = MapProfile(profile),
            Mines = mines,
            Burdens = burdens,
            IncomeRecords = income,
            Expenses = expenses,
            Goals = goals,
            Notifications = notifications,
            Summary = summary
        };
    }

    private async Task PopulateCurrencyDisplaysAsync(
        IReadOnlyList<Mine> mines,
        IReadOnlyList<Burden> burdens,
        IReadOnlyList<IncomeRecord> income,
        IReadOnlyList<Expense> expenses,
        string reportingCurrency,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var mine in mines)
        {
            mine.ProfileCurrentValue = await currencyDisplayService.ConvertAsync(mine.CurrentValue, mine.Currency, reportingCurrency, today, cancellationToken);
            mine.ProfileGrowth = await currencyDisplayService.ConvertAsync(mine.Growth, mine.Currency, reportingCurrency, today, cancellationToken);
            mine.ProfileMonthlyIncome = await currencyDisplayService.ConvertAsync(mine.MonthlyIncome, mine.Currency, reportingCurrency, today, cancellationToken);
        }

        foreach (var burden in burdens)
        {
            burden.ProfileBalance = await currencyDisplayService.ConvertAsync(burden.Balance, burden.Currency, reportingCurrency, today, cancellationToken);
            burden.ProfileOriginalAmount = await currencyDisplayService.ConvertAsync(burden.OriginalAmount, burden.Currency, reportingCurrency, today, cancellationToken);
            burden.ProfileMonthlyPayment = await currencyDisplayService.ConvertAsync(burden.MonthlyPayment, burden.Currency, reportingCurrency, today, cancellationToken);
        }

        foreach (var record in income)
        {
            var date = DateOnly.TryParse(record.Date, out var recordDate)
                ? recordDate
                : today;
            record.ProfileAmount = await currencyDisplayService.ConvertAsync(record.Amount, record.Currency, reportingCurrency, date, cancellationToken);
        }

        foreach (var expense in expenses)
        {
            var date = string.Equals(expense.Frequency, "one-off", StringComparison.OrdinalIgnoreCase)
                && DateTimeOffset.TryParse(expense.CreatedAt, out var createdAt)
                    ? DateOnly.FromDateTime(createdAt.Date)
                    : today;
            expense.ProfileAmount = await currencyDisplayService.ConvertAsync(expense.Amount, expense.Currency, reportingCurrency, date, cancellationToken);
        }
    }

    private static DashboardSummary CalculateProfileCurrencySummary(
        IReadOnlyList<Mine> mines,
        IReadOnlyList<Burden> burdens,
        IReadOnlyList<IncomeRecord> income,
        IReadOnlyList<Expense> expenses,
        string reportingCurrency)
    {
        var valuedMines = mines.Where(HasCurrentValuation).ToList();
        var totalMinesValues = valuedMines.Select(item => item.ProfileCurrentValue?.ConvertedAmount).ToList();
        var totalBurdenValues = burdens.Select(item => item.ProfileBalance?.ConvertedAmount).ToList();
        var passiveIncomeValues = valuedMines.Select(item => item.ProfileMonthlyIncome?.ConvertedAmount)
            .Concat(income
                .Where(item => item.Classification == IncomeClass.PassiveMineGenerated && ParseFrequency(item.Frequency) != RecordFrequency.OneOff)
                .Select(item => MonthlyEquivalent(item.ProfileAmount?.ConvertedAmount, ParseFrequency(item.Frequency))))
            .ToList();
        var activeIncomeValues = income
            .Where(item => item.Classification == IncomeClass.Active && ParseFrequency(item.Frequency) != RecordFrequency.OneOff)
            .Select(item => MonthlyEquivalent(item.ProfileAmount?.ConvertedAmount, ParseFrequency(item.Frequency)))
            .ToList();
        var recurringExpenseValues = expenses
            .Where(item => ParseFrequency(item.Frequency) != RecordFrequency.OneOff)
            .Select(item => MonthlyEquivalent(item.ProfileAmount?.ConvertedAmount, ParseFrequency(item.Frequency)))
            .ToList();
        var growthValues = valuedMines.Select(item => item.ProfileGrowth?.ConvertedAmount).ToList();
        var purchaseCostValues = valuedMines.Select(item => item.ProfileCurrentValue?.AppliedRate is { } rate
            ? decimal.Round(item.PurchaseCost * rate, 2, MidpointRounding.AwayFromZero)
            : (decimal?)null).ToList();

        var minesAvailable = TrySum(totalMinesValues, out var totalMines);
        var burdensAvailable = TrySum(totalBurdenValues, out var totalBurdens);
        var passiveAvailable = TrySum(passiveIncomeValues, out var passiveIncome);
        var activeAvailable = TrySum(activeIncomeValues, out var activeIncome);
        var expensesAvailable = TrySum(recurringExpenseValues, out var recurringExpenses);
        var growthAvailable = TrySum(growthValues, out var growth);
        var purchaseCostAvailable = TrySum(purchaseCostValues, out var purchaseCost);
        var unavailable = !minesAvailable || !burdensAvailable || !passiveAvailable || !activeAvailable
            || !expensesAvailable || !growthAvailable || !purchaseCostAvailable;
        var freedomRatio = recurringExpenses <= 0m
            ? passiveIncome > 0m ? 100m : 0m
            : Math.Clamp(passiveIncome / recurringExpenses * 100m, 0m, 100m);

        return new DashboardSummary
        {
            Currency = reportingCurrency,
            HasUnavailableConversions = unavailable,
            TotalMines = minesAvailable ? totalMines : 0m,
            TotalBurdens = burdensAvailable ? totalBurdens : 0m,
            NetWealth = minesAvailable && burdensAvailable ? totalMines - totalBurdens : 0m,
            PassiveIncomeMonthly = passiveAvailable ? passiveIncome : 0m,
            ActiveIncomeMonthly = activeAvailable ? activeIncome : 0m,
            RecurringExpensesMonthly = expensesAvailable ? recurringExpenses : 0m,
            FreedomRatio = passiveAvailable && expensesAvailable ? Math.Round(freedomRatio, 0) : 0m,
            TotalGrowth = growthAvailable ? growth : 0m,
            TotalGrowthPct = growthAvailable && purchaseCostAvailable && purchaseCost > 0m
                ? Math.Round(growth / purchaseCost * 100m, 1)
                : 0m
        };
    }

    private static decimal? MonthlyEquivalent(decimal? amount, RecordFrequency frequency) =>
        amount is null ? null : MemberRecordService.MonthlyEquivalent(amount.Value, frequency);

    private static bool TrySum(IReadOnlyCollection<decimal?> values, out decimal sum)
    {
        sum = 0m;
        if (values.Any(value => value is null))
        {
            return false;
        }

        sum = values.Sum(value => value!.Value);
        return true;
    }

    public static DashboardSummary CalculateSummary(
        IReadOnlyList<Mine> mines,
        IReadOnlyList<Burden> burdens,
        IReadOnlyList<IncomeRecord> income,
        IReadOnlyList<Expense> expenses,
        bool comparable,
        string currency)
    {
        if (!comparable)
            return new DashboardSummary { HasMixedCurrencies = true, Currency = string.Empty };

        var valuedMines = mines.Where(HasCurrentValuation).ToList();
        var totalMines = valuedMines.Sum(item => item.CurrentValue);
        var totalBurdens = burdens.Sum(item => item.Balance);
        var passiveIncome = mines.Sum(item => item.MonthlyIncome) + income
            .Where(item => item.Classification == IncomeClass.PassiveMineGenerated)
            .Sum(item => MemberRecordService.MonthlyEquivalent(item.Amount, ParseFrequency(item.Frequency)));
        var activeIncome = income
            .Where(item => item.Classification == IncomeClass.Active)
            .Sum(item => MemberRecordService.MonthlyEquivalent(item.Amount, ParseFrequency(item.Frequency)));
        var recurringExpenses = expenses.Sum(item => MemberRecordService.MonthlyEquivalent(item.Amount, ParseFrequency(item.Frequency)));
        var growth = valuedMines.Sum(item => item.Growth);
        var purchaseCost = valuedMines.Sum(item => item.PurchaseCost);
        var freedomRatio = recurringExpenses <= 0
            ? passiveIncome > 0 ? 100m : 0m
            : Math.Clamp(passiveIncome / recurringExpenses * 100m, 0m, 100m);

        return new DashboardSummary
        {
            Currency = currency,
            TotalMines = totalMines,
            TotalBurdens = totalBurdens,
            NetWealth = totalMines - totalBurdens,
            PassiveIncomeMonthly = passiveIncome,
            ActiveIncomeMonthly = activeIncome,
            RecurringExpensesMonthly = recurringExpenses,
            FreedomRatio = Math.Round(freedomRatio, 0),
            TotalGrowth = growth,
            TotalGrowthPct = purchaseCost > 0 ? Math.Round(growth / purchaseCost * 100m, 1) : 0m
        };
    }

    private static bool HasCurrentValuation(Mine mine) =>
        mine.HasCurrentValuation
        && (mine.Type != MineType.ForeignCurrency || mine.Metadata?.CurrentSellRate is > 0);

    private static RecordFrequency ParseFrequency(string frequency) => frequency.ToLowerInvariant() switch
    {
        "annual" => RecordFrequency.Annual,
        "one-off" => RecordFrequency.OneOff,
        _ => RecordFrequency.Monthly
    };

    private static MinerProfile MapProfile(MinerProfileView? profile) => profile is null
        ? new()
        : new MinerProfile
        {
            Name = profile.DisplayName ?? string.Empty,
            Email = profile.Email,
            Country = profile.CountryName ?? string.Empty,
            Currency = profile.CurrencyCode ?? string.Empty,
            Language = profile.Language ?? string.Empty,
            JoinedDate = profile.CreatedAt.ToString("yyyy-MM-dd"),
            OnboardingStatus = profile.OnboardingStatus,
            OnboardingStep = profile.OnboardingStep
        };
}
