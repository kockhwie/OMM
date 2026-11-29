using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Executes Call 1 (Question Understanding) via <see cref="IAiProvider"/> and validates the structured JSON output.
/// </summary>
public sealed class QuestionUnderstandingService(
    IAiProvider aiProvider,
    IAiModelCircuitBreaker circuitBreaker,
    ILogger<QuestionUnderstandingService> logger,
    ICrystalBallCache? cache = null) : IQuestionUnderstandingService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    public async Task<QuestionUnderstandingResult> UnderstandAsync(
        string userQuestion,
        string correlationId,
        string? optionalMarketContext = null,
        bool capturePromptTrace = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userQuestion))
        {
            throw new ArgumentException("User question cannot be empty.", nameof(userQuestion));
        }

        var request = new AiCompletionRequest(
            CorrelationId: correlationId,
            Purpose: AiPurpose.QuestionUnderstanding,
            SystemInstruction: Call1QuestionUnderstandingPrompt.SystemInstruction,
            UserContent: Call1QuestionUnderstandingPrompt.BuildUserContent(userQuestion, optionalMarketContext),
            ResponseSchema: Call1QuestionUnderstandingPrompt.BuildResponseSchema(),
            PromptVersion: Call1QuestionUnderstandingPrompt.PromptVersion,
            SchemaVersion: Call1QuestionUnderstandingPrompt.SchemaVersion,
            Temperature: 0.1);

        var cacheKeyMaterial = JsonSerializer.Serialize(new
        {
            request.PromptVersion,
            request.SchemaVersion,
            Question = NormalizeQuestion(userQuestion),
            MarketContext = NormalizeQuestion(optionalMarketContext ?? string.Empty)
        });
        if (cache?.TryGet<Call1Output>("question-understanding", cacheKeyMaterial, out var cachedOutput) == true &&
            cachedOutput is not null)
        {
            return new QuestionUnderstandingResult(
                Succeeded: true,
                Output: cachedOutput,
                AiResult: AiCompletionResult.FromCache(JsonSerializer.Serialize(cachedOutput)) with
                {
                    PromptTraces = capturePromptTrace ? [AiPromptTrace.FromRequest(request, providerAttempts: 0)] : []
                },
                ValidationErrors: []);
        }

        var completion = await AiValidatedCompletion.CompleteAsync(
            aiProvider,
            circuitBreaker,
            request,
            Call1OutputValidator.ValidateAndParse,
            capturePromptTrace,
            cancellationToken);
        var aiResult = completion.AiResult;
        if (!aiResult.Succeeded)
        {
            logger.LogWarning(
                "Crystal Ball Call 1 failed for correlation {CorrelationId}: {ErrorCode} - {ErrorMessage}",
                correlationId, aiResult.ErrorCode, aiResult.ErrorMessage);

            return new QuestionUnderstandingResult(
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
                "Crystal Ball Call 1 schema validation failed for correlation {CorrelationId}: {Errors}",
                correlationId, string.Join("; ", validationErrors));

            return new QuestionUnderstandingResult(
                Succeeded: false,
                Output: null,
                AiResult: aiResult,
                ValidationErrors: validationErrors);
        }

        cache?.Set("question-understanding", cacheKeyMaterial, output, CacheLifetime);
        return new QuestionUnderstandingResult(
            Succeeded: true,
            Output: output,
            AiResult: aiResult,
            ValidationErrors: []);
    }

    private static string NormalizeQuestion(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
