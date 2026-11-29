using System.Text.Json;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Strict validator for AI Call 3 (Portfolio &amp; Playbook) output.
/// Enforces holding_token ownership, blocks forbidden AI-calculated or PII fields,
/// validates recommendation actions, and checks opportunity/risk consistency.
/// </summary>
public static class Call3OutputValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> Directions = new(Call2AllowedValues.ImpactDirections, StringComparer.Ordinal);
    private static readonly HashSet<string> Sensitivities = new(Call2AllowedValues.ImpactStrengths, StringComparer.Ordinal);
    private static readonly HashSet<string> OppRisks = new(Call2AllowedValues.OpportunityOrRiskValues, StringComparer.Ordinal);
    private static readonly HashSet<string> RecStatuses = new(Call3AllowedValues.RecommendationStatuses, StringComparer.Ordinal);
    private static readonly HashSet<string> RecActions = new(Call3AllowedValues.RecommendationActions, StringComparer.Ordinal);
    private static readonly HashSet<string> Forbidden = new(Call3AllowedValues.ForbiddenFields, StringComparer.OrdinalIgnoreCase);

    public static (Call3Output? Output, IReadOnlyList<string> Errors) ValidateAndParse(
        string? rawJson,
        CrystalBallPortfolioSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return (null, ["Call 3 JSON payload is empty."]);
        }

        var errors = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            CheckForbiddenFields(doc.RootElement, errors);
        }
        catch (JsonException ex)
        {
            return (null, [$"Malformed Call 3 JSON: {ex.Message}"]);
        }

        Call3Output? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<Call3Output>(rawJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            return (null, [$"Malformed Call 3 JSON: {ex.Message}"]);
        }

        if (parsed is null)
        {
            return (null, ["Call 3 JSON deserialized to null."]);
        }

        var validTokens = snapshot.Holdings.Select(h => h.HoldingToken).ToHashSet(StringComparer.Ordinal);

        if (parsed.PortfolioImpacts is null)
        {
            errors.Add("portfolio_impacts must be an array.");
        }
        else
        {
            for (var i = 0; i < parsed.PortfolioImpacts.Count; i++)
            {
                var impact = parsed.PortfolioImpacts[i];
                if (string.IsNullOrWhiteSpace(impact.HoldingToken) || !validTokens.Contains(impact.HoldingToken))
                    errors.Add($"portfolio_impacts[{i}].holding_token '{impact.HoldingToken}' is not in the authorised snapshot.");

                if (!Directions.Contains(impact.ImpactDirection ?? string.Empty))
                    errors.Add($"portfolio_impacts[{i}].impact_direction '{impact.ImpactDirection}' is invalid.");

                if (!Sensitivities.Contains(impact.ScenarioSensitivity ?? string.Empty))
                    errors.Add($"portfolio_impacts[{i}].scenario_sensitivity '{impact.ScenarioSensitivity}' is invalid.");

                if (!OppRisks.Contains(impact.OpportunityOrRisk ?? string.Empty))
                    errors.Add($"portfolio_impacts[{i}].opportunity_or_risk '{impact.OpportunityOrRisk}' is invalid.");

                if ((impact.ImpactDirection, impact.OpportunityOrRisk) is ("POSITIVE", "RISK") or ("NEGATIVE", "OPPORTUNITY") or ("INSUFFICIENT_INFORMATION", "OPPORTUNITY" or "RISK"))
                    errors.Add($"portfolio_impacts[{i}].opportunity_or_risk '{impact.OpportunityOrRisk}' is inconsistent with impact_direction '{impact.ImpactDirection}'.");
            }
        }

        if (parsed.ProfessionalView is null)
        {
            errors.Add("professional_view is required.");
        }
        else
        {
            if (!RecStatuses.Contains(parsed.ProfessionalView.RecommendationStatus ?? string.Empty))
                errors.Add($"Invalid professional_view.recommendation_status '{parsed.ProfessionalView.RecommendationStatus}'.");
            if (!RecActions.Contains(parsed.ProfessionalView.PrimaryRecommendation ?? string.Empty))
                errors.Add($"Invalid professional_view.primary_recommendation '{parsed.ProfessionalView.PrimaryRecommendation}'.");
            if (!Sensitivities.Contains(parsed.ProfessionalView.Confidence ?? string.Empty))
                errors.Add($"Invalid professional_view.confidence '{parsed.ProfessionalView.Confidence}'.");
            if (string.IsNullOrWhiteSpace(parsed.ProfessionalView.Rationale))
                errors.Add("professional_view.rationale is required.");
        }

        if (parsed.MonitoringPlan is null)
            errors.Add("monitoring_plan must be an array.");
        if (string.IsNullOrWhiteSpace(parsed.Disclaimer))
            errors.Add("disclaimer is required.");

        return errors.Count == 0 ? (parsed, []) : (null, errors);
    }

    private static void CheckForbiddenFields(JsonElement element, List<string> errors)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (Forbidden.Contains(prop.Name))
                {
                    errors.Add($"Forbidden field '{prop.Name}' detected in Call 3 AI output.");
                }

                CheckForbiddenFields(prop.Value, errors);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                CheckForbiddenFields(item, errors);
            }
        }
    }
}
