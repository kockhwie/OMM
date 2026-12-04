using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OMM.Shared.CrystalBall;
using Xunit;

namespace OMM.Shared.Tests.CrystalBall;

public sealed class Call1QuestionUnderstandingTests
{
    private sealed class FakeAiProvider(AiCompletionResult result) : IAiProvider
    {
        public string ProviderName => "Fake";
        public AiCompletionRequest? LastRequest { get; private set; }
        public int CallCount { get; private set; }

        public Task<AiCompletionResult> CompleteJsonAsync(
            AiCompletionRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastRequest = request;
            return Task.FromResult(result);
        }
    }

    private const string ValidWhatIfJson = """
        {
          "primary_intent": "WHAT_IF",
          "secondary_intents": ["SECTOR_SCENARIO", "PORTFOLIO_SPECIFIC"],
          "claim_status": "NOT_APPLICABLE",
          "financial_relevance": "HIGH",
          "confidence": 0.86,
          "time_framing": {
            "question_time": "FUTURE",
            "explicit_year": 2027,
            "time_horizon": "MEDIUM_TERM",
            "event_status": "HYPOTHETICAL",
            "historical_references": []
          },
          "portfolio_analysis_applicable": true,
          "entities": {
            "companies": [],
            "tickers": [],
            "sectors": ["Technology"],
            "countries": ["Malaysia"],
            "currencies": ["MYR"],
            "assets": ["stocks"],
            "dates": ["2027"],
            "events": ["AI bubble burst"]
          },
          "required_data": ["SECTOR_TAXONOMY", "USER_PORTFOLIO"],
          "clarifying_questions": []
        }
        """;

    [Fact]
    public void ValidateAndParse_ValidPayload_Succeeds()
    {
        var (output, errors) = Call1OutputValidator.ValidateAndParse(ValidWhatIfJson);

        Assert.NotNull(output);
        Assert.Empty(errors);
        Assert.Equal("WHAT_IF", output.PrimaryIntent);
        Assert.Equal(2027, output.TimeFraming.ExplicitYear);
        Assert.True(output.PortfolioAnalysisApplicable);
    }

    [Fact]
    public void ValidateAndParse_InvalidEnum_ReturnsError()
    {
        var invalidJson = ValidWhatIfJson.Replace("\"WHAT_IF\"", "\"MADE_UP_INTENT\"");

        var (output, errors) = Call1OutputValidator.ValidateAndParse(invalidJson);

        Assert.Null(output);
        Assert.Contains(errors, e => e.Contains("primary_intent"));
    }

    [Fact]
    public async Task UnderstandAsync_UnknownWithClarifyingQuestions_FlagsClarification()
    {
        var unknownJson = ValidWhatIfJson
            .Replace("\"WHAT_IF\"", "\"UNKNOWN\"")
            .Replace("\"clarifying_questions\": []", "\"clarifying_questions\": [\"Which sector are you asking about?\"]");

        var aiResult = new AiCompletionResult(true, unknownJson, "gemini-2.5-flash", 1, 120, 80, 320, 0m, false, false);
        var circuitBreaker = new AiModelCircuitBreaker(
            Options.Create(new CrystalBallAiOptions()),
            TimeProvider.System,
            NullLogger<AiModelCircuitBreaker>.Instance);
        var service = new QuestionUnderstandingService(
            new FakeAiProvider(aiResult),
            circuitBreaker,
            NullLogger<QuestionUnderstandingService>.Instance);

        var result = await service.UnderstandAsync(
            "What happens if it drops?",
            "corr-1",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded);
        Assert.True(result.ShouldAwaitClarification);
        Assert.Single(result.Output!.ClarifyingQuestions);
    }

    [Fact]
    public async Task UnderstandAsync_ReusesValidatedOutputForNormalizedQuestion()
    {
        var provider = new FakeAiProvider(new AiCompletionResult(true, ValidWhatIfJson, "test-model", 1, 120, 80, 320, 0m, false, false));
        var cache = new InMemoryCrystalBallCache();
        var service = new QuestionUnderstandingService(
            provider,
            new AiModelCircuitBreaker(
                Options.Create(new CrystalBallAiOptions()),
                TimeProvider.System,
                NullLogger<AiModelCircuitBreaker>.Instance),
            NullLogger<QuestionUnderstandingService>.Instance,
            cache);

        var first = await service.UnderstandAsync(
            "What happens if rates rise?",
            "first-correlation",
            cancellationToken: TestContext.Current.CancellationToken);
        var second = await service.UnderstandAsync(
            "  WHAT   HAPPENS IF RATES RISE?  ",
            "second-correlation",
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Equal(1, provider.CallCount);
        Assert.True(second.AiResult.IsCacheHit);
        Assert.Equal(0, second.AiResult.InputTokens);
        Assert.Equal(0m, second.AiResult.EstimatedCostUsd);
    }
}
