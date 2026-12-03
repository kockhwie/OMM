using System.Text.Json;
using OMM.Shared.Models.Finance;

namespace OMM.Shared.Validation;

/// <summary>Shared structural checks for effective-dated dividend tax treatment reference data.</summary>
public static class DividendTaxTreatmentRuleValidator
{
    public static IReadOnlyList<string> Validate(DividendTaxTreatmentRule rule)
    {
        var errors = new List<string>();
        CheckCode(rule.JurisdictionCode, 8, "Jurisdiction", errors);
        CheckCode(rule.TaxCategoryCode, 40, "Tax category", errors);
        CheckCode(rule.HolderCategoryCode, 32, "Holder category", errors);
        CheckCode(rule.ResidencyCode, 24, "Residency", errors);
        CheckCode(rule.CalculationMethodCode, 40, "Calculation method", errors);

        if (rule.EffectiveTo.HasValue && rule.EffectiveTo.Value < rule.EffectiveFrom)
            errors.Add("Effective-to date must be on or after effective-from date.");
        if (rule.RatePercent is < 0 or > 100)
            errors.Add("Rate must be between 0 and 100 percent.");
        if (rule.ThresholdAmount is < 0)
            errors.Add("Threshold amount cannot be negative.");
        if (rule.ThresholdAmount.HasValue && string.IsNullOrWhiteSpace(rule.ThresholdCurrencyCode))
            errors.Add("Select a currency when a threshold amount is entered.");

        if (string.IsNullOrWhiteSpace(rule.SourceReference))
            errors.Add("A source reference is required.");
        else if (rule.SourceReference.Trim().Length > 300)
            errors.Add("Source reference cannot exceed 300 characters.");

        if (!string.IsNullOrWhiteSpace(rule.SourceUrl))
        {
            if (rule.SourceUrl.Trim().Length > 1000)
                errors.Add("Source URL cannot exceed 1000 characters.");
            if (!Uri.TryCreate(rule.SourceUrl.Trim(), UriKind.Absolute, out var sourceUri)
                || sourceUri.Scheme is not ("http" or "https"))
                errors.Add("Source URL must be an absolute HTTP or HTTPS address.");
        }

        if (!string.IsNullOrWhiteSpace(rule.RuleParametersJson))
        {
            try
            {
                using var _ = JsonDocument.Parse(rule.RuleParametersJson);
            }
            catch (JsonException)
            {
                errors.Add("Rule parameters must contain valid JSON.");
            }
        }

        return errors;
    }

    private static void CheckCode(string? value, int maxLength, string label, ICollection<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"{label} is required.");
            return;
        }

        var code = value.Trim();
        if (code.Length > maxLength)
            errors.Add($"{label} cannot exceed {maxLength} characters.");
        if (code.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '_' or '-')))
            errors.Add($"{label} must use letters, numbers, hyphens, or underscores.");
    }
}
