using System.Text.Json;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Strict JSON schema and enum validator for AI Call 1 output (CB-106).
/// Rejects malformed JSON, missing required blocks, out-of-range numbers, and unknown enums.
/// </summary>
public static class Call1OutputValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly HashSet<string> AllowedIntents = new(Call1AllowedValues.Intents, StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedClaimStatuses = new(Call1AllowedValues.ClaimStatuses, StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedRelevances = new(Call1AllowedValues.FinancialRelevances, StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedQuestionTimes = new(Call1AllowedValues.QuestionTimes, StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedTimeHorizons = new(Call1AllowedValues.TimeHorizons, StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedEventStatuses = new(Call1AllowedValues.EventStatuses, StringComparer.Ordinal);
    private static readonly HashSet<string> AllowedRequiredData = new(Call1AllowedValues.RequiredDataValues, StringComparer.Ordinal);

    public static (Call1Output? Output, IReadOnlyList<string> Errors) ValidateAndParse(string? rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return (null, ["Call 1 JSON payload is empty."]);
        }

        Call1Output? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<Call1Output>(rawJson, JsonOptions);
        }
        catch (JsonException ex)
        {
            return (null, [$"Malformed Call 1 JSON: {ex.Message}"]);
        }

        if (parsed is null)
        {
            return (null, ["Call 1 JSON deserialized to null."]);
        }

        var errors = new List<string>();

        if (!AllowedIntents.Contains(parsed.PrimaryIntent ?? string.Empty))
            errors.Add($"Invalid primary_intent '{parsed.PrimaryIntent}'.");

        if (parsed.SecondaryIntents is null)
            errors.Add("secondary_intents must be an array.");
        else
        {
            foreach (var intent in parsed.SecondaryIntents)
            {
                if (!AllowedIntents.Contains(intent))
                    errors.Add($"Invalid secondary_intent '{intent}'.");
            }
        }

        if (!AllowedClaimStatuses.Contains(parsed.ClaimStatus ?? string.Empty))
            errors.Add($"Invalid claim_status '{parsed.ClaimStatus}'.");

        if (!AllowedRelevances.Contains(parsed.FinancialRelevance ?? string.Empty))
            errors.Add($"Invalid financial_relevance '{parsed.FinancialRelevance}'.");

        if (parsed.Confidence < 0m || parsed.Confidence > 1m)
            errors.Add($"confidence {parsed.Confidence} must be between 0.00 and 1.00.");

        if (parsed.TimeFraming is null)
        {
            errors.Add("time_framing is required.");
        }
        else
        {
            if (!AllowedQuestionTimes.Contains(parsed.TimeFraming.QuestionTime ?? string.Empty))
                errors.Add($"Invalid time_framing.question_time '{parsed.TimeFraming.QuestionTime}'.");

            if (!AllowedTimeHorizons.Contains(parsed.TimeFraming.TimeHorizon ?? string.Empty))
                errors.Add($"Invalid time_framing.time_horizon '{parsed.TimeFraming.TimeHorizon}'.");

            if (!AllowedEventStatuses.Contains(parsed.TimeFraming.EventStatus ?? string.Empty))
                errors.Add($"Invalid time_framing.event_status '{parsed.TimeFraming.EventStatus}'.");

            if (parsed.TimeFraming.ExplicitYear is int year && (year < 1900 || year > 2150))
                errors.Add($"time_framing.explicit_year {year} is out of valid 4-digit range.");

            if (parsed.TimeFraming.HistoricalReferences is null)
                errors.Add("time_framing.historical_references must be an array.");
        }

        if (parsed.Entities is null)
        {
            errors.Add("entities is required.");
        }
        else if (parsed.Entities.Companies is null || parsed.Entities.Tickers is null ||
                 parsed.Entities.Sectors is null || parsed.Entities.Countries is null ||
                 parsed.Entities.Currencies is null || parsed.Entities.Assets is null ||
                 parsed.Entities.Dates is null || parsed.Entities.Events is null)
        {
            errors.Add("All entity arrays (companies, tickers, sectors, countries, currencies, assets, dates, events) are required.");
        }

        if (parsed.RequiredData is null)
            errors.Add("required_data must be an array.");
        else
        {
            foreach (var item in parsed.RequiredData)
            {
                if (!AllowedRequiredData.Contains(item))
                    errors.Add($"Invalid required_data value '{item}'.");
            }
        }

        if (parsed.ClarifyingQuestions is null)
            errors.Add("clarifying_questions must be an array.");

        return errors.Count == 0 ? (parsed, []) : (null, errors);
    }
}
