using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Public.Data.Entities;

namespace OMM.Public.Services;

public sealed record DividendReceiptComponentInput(
    string ComponentTypeCode,
    string DisplayLabel,
    string TaxCategoryCode,
    decimal GrossAmountPerShare,
    decimal ActualTaxWithheldAmount,
    string? AppliedMethodCode = null,
    decimal? AppliedRatePercent = null,
    int? AppliedTaxTreatmentRuleId = null,
    int? DividendDistributionComponentId = null);

public sealed record RecordDividendReceiptInput(
    int StockId,
    int? DividendDistributionId,
    DateOnly? ExDate,
    DateOnly? RecordDate,
    DateOnly PaymentDate,
    decimal SharesAtRecordDate,
    string CurrencyCode,
    string? Notes,
    IReadOnlyList<DividendReceiptComponentInput> Components);

public sealed record DividendReceiptSummary(
    Guid Id,
    DateOnly PaymentDate,
    string StockCode,
    string StockName,
    decimal GrossAmount,
    decimal TaxWithheldAmount,
    decimal NetAmount,
    string CurrencyCode);

public sealed class DividendReceiptService(IDbContextFactory<ApplicationDbContext> dbContextFactory)
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<DividendReceiptSummary>> GetRecentAsync(
        string userId,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return [];

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await (
            from receipt in db.DividendReceipts.AsNoTracking()
            join stock in db.Stocks.IgnoreQueryFilters() on receipt.StockId equals stock.Id
            where receipt.UserId == userId
            orderby receipt.PaymentDate descending, receipt.CreatedAt descending
            select new DividendReceiptSummary(
                receipt.Id,
                receipt.PaymentDate,
                stock.StockCode,
                stock.ShortName_EN,
                receipt.GrossAmount,
                receipt.TaxWithheldAmount,
                receipt.NetAmount,
                receipt.CurrencyCode))
            .Take(Math.Clamp(take, 1, 100))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> RecordAsync(
        string userId,
        RecordDividendReceiptInput input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("A signed-in member is required to record a dividend receipt.", nameof(userId));
        if (input.StockId <= 0 || input.SharesAtRecordDate <= 0)
            throw new ArgumentException("Select a stock and enter a positive share balance.", nameof(input));
        if (input.PaymentDate == default)
            throw new ArgumentException("Enter the payment date.", nameof(input));
        if (input.Components is null || input.Components.Count == 0)
            throw new ArgumentException("Add at least one distribution component.", nameof(input));

        var currencyCode = input.CurrencyCode.Trim().ToUpperInvariant();
        if (currencyCode.Length != 3)
            throw new ArgumentException("Select a valid three-letter currency code.", nameof(input));
        if (!string.IsNullOrWhiteSpace(input.Notes) && input.Notes.Trim().Length > 500)
            throw new ArgumentException("Notes cannot exceed 500 characters.", nameof(input));

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var stockCurrency = await db.Stocks.IgnoreQueryFilters()
            .Where(stock => stock.Id == input.StockId && !stock.IsDeleted)
            .Select(stock => stock.Currency)
            .SingleOrDefaultAsync(cancellationToken);
        if (stockCurrency is null)
            throw new ArgumentException("The selected stock could not be found.", nameof(input));
        if (!string.Equals(stockCurrency, currencyCode, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The receipt currency must match the stock's listing currency.", nameof(input));

        if (input.DividendDistributionId is int distributionId)
        {
            var distributionMatches = await db.DividendDistributions.IgnoreQueryFilters()
                .AnyAsync(distribution => distribution.Id == distributionId
                    && distribution.StockId == input.StockId
                    && !distribution.IsDeleted,
                    cancellationToken);
            if (!distributionMatches)
                throw new ArgumentException("The selected distribution does not belong to this stock.", nameof(input));
        }

        foreach (var component in input.Components)
        {
            if (component.DividendDistributionComponentId is int distributionComponentId)
            {
                var componentMatches = await db.DividendDistributionComponents.IgnoreQueryFilters()
                    .AnyAsync(candidate => candidate.Id == distributionComponentId
                        && !candidate.DividendDistribution.IsDeleted
                        && candidate.DividendDistribution.StockId == input.StockId
                        && (input.DividendDistributionId == null || candidate.DividendDistributionId == input.DividendDistributionId),
                        cancellationToken);
                if (!componentMatches)
                    throw new ArgumentException("A selected distribution component does not belong to this stock/event.", nameof(input));
            }
        }

        var receipt = new DividendReceiptEntity
        {
            UserId = userId,
            StockId = input.StockId,
            DividendDistributionId = input.DividendDistributionId,
            ExDate = input.ExDate,
            RecordDate = input.RecordDate,
            PaymentDate = input.PaymentDate,
            SharesAtRecordDate = input.SharesAtRecordDate,
            CurrencyCode = currencyCode,
            Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        var totalGross = 0m;
        var totalWithheld = 0m;
        var totalNet = 0m;
        var sortOrder = 0;

        foreach (var component in input.Components)
        {
            var typeCode = NormalizeCode(component.ComponentTypeCode, "OTHER", 40, "component type");
            var taxCategoryCode = NormalizeCode(component.TaxCategoryCode, "OTHER", 40, "tax category");
            var label = NormalizeLabel(component.DisplayLabel);
            if (component.GrossAmountPerShare < 0 || component.ActualTaxWithheldAmount < 0)
                throw new ArgumentException("Component amounts cannot be negative.", nameof(input));
            if (component.AppliedRatePercent is < 0 or > 100)
                throw new ArgumentException("An applied tax rate must be between 0 and 100 percent.", nameof(input));

            var gross = decimal.Round(component.GrossAmountPerShare * input.SharesAtRecordDate, 2, MidpointRounding.AwayFromZero);
            var withheld = decimal.Round(component.ActualTaxWithheldAmount, 2, MidpointRounding.AwayFromZero);
            if (withheld > gross)
                throw new ArgumentException($"Tax withheld for '{label}' cannot exceed its gross amount.", nameof(input));
            var net = gross - withheld;

            var ruleSnapshot = await BuildTaxRuleSnapshotAsync(db, component, taxCategoryCode, input.PaymentDate, cancellationToken);
            receipt.Components.Add(new DividendReceiptComponentEntity
            {
                UserId = userId,
                ComponentTypeCode = typeCode,
                DisplayLabel = label,
                TaxCategoryCode = taxCategoryCode,
                GrossAmountPerShare = component.GrossAmountPerShare,
                GrossAmount = gross,
                TaxWithheldAmount = withheld,
                NetAmount = net,
                CurrencyCode = currencyCode,
                AppliedMethodCode = string.IsNullOrWhiteSpace(component.AppliedMethodCode) ? null : component.AppliedMethodCode.Trim(),
                AppliedRatePercent = component.AppliedRatePercent,
                DividendTaxTreatmentRuleId = component.AppliedTaxTreatmentRuleId,
                AppliedTaxRuleSnapshotJson = ruleSnapshot,
                DividendDistributionComponentId = component.DividendDistributionComponentId,
                SortOrder = sortOrder++,
                CreatedAt = DateTimeOffset.UtcNow
            });
            totalGross += gross;
            totalWithheld += withheld;
            totalNet += net;
        }

        receipt.GrossAmount = totalGross;
        receipt.TaxWithheldAmount = totalWithheld;
        receipt.NetAmount = totalNet;
        db.DividendReceipts.Add(receipt);
        await db.SaveChangesAsync(cancellationToken);
        return receipt.Id;
    }

    private static async Task<string?> BuildTaxRuleSnapshotAsync(
        ApplicationDbContext db,
        DividendReceiptComponentInput input,
        string taxCategoryCode,
        DateOnly paymentDate,
        CancellationToken cancellationToken)
    {
        if (input.AppliedTaxTreatmentRuleId is not int ruleId)
        {
            if (string.IsNullOrWhiteSpace(input.AppliedMethodCode) && input.AppliedRatePercent is null)
                return null;

            return JsonSerializer.Serialize(new
            {
                Source = "MemberEntered",
                MethodCode = input.AppliedMethodCode,
                RatePercent = input.AppliedRatePercent,
                CapturedAtUtc = DateTimeOffset.UtcNow
            }, SnapshotJsonOptions);
        }

        var rule = await db.DividendTaxTreatmentRules.IgnoreQueryFilters()
            .SingleOrDefaultAsync(candidate => candidate.Id == ruleId && !candidate.IsDeleted, cancellationToken)
            ?? throw new ArgumentException("The selected tax-treatment rule could not be found.", nameof(input));

        if (!string.Equals(rule.TaxCategoryCode, taxCategoryCode, StringComparison.OrdinalIgnoreCase)
            || paymentDate < rule.EffectiveFrom
            || (rule.EffectiveTo.HasValue && paymentDate > rule.EffectiveTo.Value))
        {
            throw new ArgumentException("The selected tax-treatment rule does not match this component or payment date.", nameof(input));
        }

        return JsonSerializer.Serialize(new
        {
            rule.JurisdictionCode,
            rule.TaxCategoryCode,
            rule.HolderCategoryCode,
            rule.ResidencyCode,
            rule.CalculationMethodCode,
            rule.EffectiveFrom,
            rule.EffectiveTo,
            rule.RatePercent,
            rule.ThresholdAmount,
            rule.ThresholdCurrencyCode,
            rule.IsFinalTax,
            rule.SourceReference,
            rule.SourceUrl,
            rule.RuleParametersJson,
            CapturedAtUtc = DateTimeOffset.UtcNow
        }, SnapshotJsonOptions);
    }

    private static string NormalizeCode(string? value, string fallback, int maxLength, string fieldName)
    {
        var code = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim().ToUpperInvariant();
        if (code.Length > maxLength)
            throw new ArgumentException($"The {fieldName} is too long.", nameof(value));
        return code;
    }

    private static string NormalizeLabel(string? value)
    {
        var label = string.IsNullOrWhiteSpace(value) ? "Distribution" : value.Trim();
        if (label.Length > 200)
            throw new ArgumentException("A component label cannot exceed 200 characters.", nameof(value));
        return label;
    }
}
