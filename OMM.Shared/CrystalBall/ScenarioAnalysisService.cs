using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Executes Call 2 (Scenario Map) via <see cref="IAiProvider"/> and validates all sector mappings,
/// transmission graph references, dual-path rules, and source allow-listing.
/// </summary>
public sealed class ScenarioAnalysisService(
    IAiProvider aiProvider,
    IAiModelCircuitBreaker circuitBreaker,
    ILogger<ScenarioAnalysisService> logger,
    ICrystalBallCache? cache = null) : IScenarioAnalysisService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    public async Task<ScenarioAnalysisResult> AnalyseScenarioAsync(
        string userQuestion,
        Call1Output call1,
        CrystalBallRetrievalResult retrieval,
        string correlationId,
        bool capturePromptTrace = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userQuestion);
        ArgumentNullException.ThrowIfNull(call1);
        ArgumentNullException.ThrowIfNull(retrieval);

        var request = new AiCompletionRequest(
            CorrelationId: correlationId,
            Purpose: AiPurpose.ScenarioAnalysis,
            SystemInstruction: Call2ScenarioMapPrompt.SystemInstruction,
            UserContent: Call2ScenarioMapPrompt.BuildUserContent(userQuestion, call1, retrieval),
            ResponseSchema: Call2ScenarioMapPrompt.BuildResponseSchema(),
            PromptVersion: Call2ScenarioMapPrompt.PromptVersion,
            SchemaVersion: Call2ScenarioMapPrompt.SchemaVersion,
            Temperature: 0.2);

        var cacheKeyMaterial = JsonSerializer.Serialize(new
        {
            request.PromptVersion,
            request.SchemaVersion,
            Question = NormalizeQuestion(userQuestion),
            QuestionUnderstanding = call1,
            retrieval.Sectors,
            Stocks = retrieval.MatchedStocks,
            retrieval.HistoricalEvents,
            retrieval.SectorTaxonomyVersion,
            retrieval.DataCoverageStatus
        });
        if (cache?.TryGet<Call2Output>("scenario-analysis", cacheKeyMaterial, out var cachedOutput) == true &&
            cachedOutput is not null)
        {
            var (cachedValidatedOutput, _) = Call2OutputValidator.ValidateAndParse(
                JsonSerializer.Serialize(cachedOutput),
                call1,
                retrieval.Sectors);
            if (cachedValidatedOutput is not null)
            {
                return new ScenarioAnalysisResult(
                    Succeeded: true,
                    Output: cachedValidatedOutput,
                    AiResult: AiCompletionResult.FromCache(JsonSerializer.Serialize(cachedValidatedOutput)) with
                    {
                        PromptTraces = capturePromptTrace ? [AiPromptTrace.FromRequest(request, providerAttempts: 0)] : []
                    },
                    ValidationErrors: []);
            }

            cache.Remove("scenario-analysis", cacheKeyMaterial);
        }

        var completion = await AiValidatedCompletion.CompleteAsync(
            aiProvider,
            circuitBreaker,
            request,
            rawJson => Call2OutputValidator.ValidateAndParse(rawJson, call1, retrieval.Sectors),
            capturePromptTrace,
            cancellationToken);
        var aiResult = completion.AiResult;
        if (!aiResult.Succeeded)
        {
            logger.LogWarning(
                "Crystal Ball Call 2 failed for correlation {CorrelationId}: {ErrorCode} - {ErrorMessage}",
                correlationId, aiResult.ErrorCode, aiResult.ErrorMessage);

            return new ScenarioAnalysisResult(
                Succeeded: false,
                Output: null,
                AiResult: aiResult,
                ValidationErrors: completion.ValidationErrors);
        }

        var output = completion.Output;
        var validationErrors = completion.ValidationErrors;

        if (output is null)
        {
            logger.LogWarning(
                "Crystal Ball Call 2 validation failed for correlation {CorrelationId}: {Errors}",
                correlationId, string.Join("; ", validationErrors));

            return new ScenarioAnalysisResult(
                Succeeded: false,
                Output: null,
                AiResult: aiResult,
                ValidationErrors: validationErrors);
        }

        cache?.Set("scenario-analysis", cacheKeyMaterial, output, CacheLifetime);
        return new ScenarioAnalysisResult(
            Succeeded: true,
            Output: output,
            AiResult: aiResult,
            ValidationErrors: []);
    }

    private static string NormalizeQuestion(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
