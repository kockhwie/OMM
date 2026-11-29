using System.Text.Json.Serialization;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Strict strongly-typed output of AI Call 1 (Question Understanding).
/// </summary>
public sealed record Call1Output(
    [property: JsonPropertyName("primary_intent")] string PrimaryIntent,
    [property: JsonPropertyName("secondary_intents")] IReadOnlyList<string> SecondaryIntents,
    [property: JsonPropertyName("claim_status")] string ClaimStatus,
    [property: JsonPropertyName("financial_relevance")] string FinancialRelevance,
    [property: JsonPropertyName("confidence")] decimal Confidence,
    [property: JsonPropertyName("time_framing")] Call1TimeFraming TimeFraming,
    [property: JsonPropertyName("portfolio_analysis_applicable")] bool PortfolioAnalysisApplicable,
    [property: JsonPropertyName("entities")] Call1Entities Entities,
    [property: JsonPropertyName("required_data")] IReadOnlyList<string> RequiredData,
    [property: JsonPropertyName("clarifying_questions")] IReadOnlyList<string> ClarifyingQuestions);

public sealed record Call1TimeFraming(
    [property: JsonPropertyName("question_time")] string QuestionTime,
    [property: JsonPropertyName("explicit_year")] int? ExplicitYear,
    [property: JsonPropertyName("time_horizon")] string TimeHorizon,
    [property: JsonPropertyName("event_status")] string EventStatus,
    [property: JsonPropertyName("historical_references")] IReadOnlyList<string> HistoricalReferences);

public sealed record Call1Entities(
    [property: JsonPropertyName("companies")] IReadOnlyList<string> Companies,
    [property: JsonPropertyName("tickers")] IReadOnlyList<string> Tickers,
    [property: JsonPropertyName("sectors")] IReadOnlyList<string> Sectors,
    [property: JsonPropertyName("countries")] IReadOnlyList<string> Countries,
    [property: JsonPropertyName("currencies")] IReadOnlyList<string> Currencies,
    [property: JsonPropertyName("assets")] IReadOnlyList<string> Assets,
    [property: JsonPropertyName("dates")] IReadOnlyList<string> Dates,
    [property: JsonPropertyName("events")] IReadOnlyList<string> Events);

public sealed record QuestionUnderstandingResult(
    bool Succeeded,
    Call1Output? Output,
    AiCompletionResult AiResult,
    IReadOnlyList<string> ValidationErrors)
{
    public bool ShouldAwaitClarification =>
        Succeeded &&
        Output is not null &&
        string.Equals(Output.PrimaryIntent, "UNKNOWN", StringComparison.OrdinalIgnoreCase) &&
        Output.ClarifyingQuestions.Count > 0;
}

public interface IQuestionUnderstandingService
{
    Task<QuestionUnderstandingResult> UnderstandAsync(
        string userQuestion,
        string correlationId,
        string? optionalMarketContext = null,
        bool capturePromptTrace = false,
        CancellationToken cancellationToken = default);
}
