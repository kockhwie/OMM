using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace OMM.Shared.CrystalBall;

/// <summary>
/// Executes Call 3 (Portfolio &amp; Playbook) via <see cref="IAiProvider"/>, validates output,
/// and computes deterministic portfolio weights and exposure priority scores on the OMM backend.
/// </summary>
public sealed class PortfolioPlaybookService(
    IAiProvider aiProvider,
    IAiModelCircuitBreaker circuitBreaker,
    ILogger<PortfolioPlaybookService> logger,
    ICrystalBallCache? cache = null) : IPortfolioPlaybookService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    private sealed record CachedPortfolioPlaybook(
        Call3Output Output,
        IReadOnlyList<CalculatedHoldingExposure> CalculatedExposures);

    public async Task<PortfolioPlaybookResult> AnalysePortfolioAsync(
        Call2Output call2,
        CrystalBallPortfolioSnapshot portfolioSnapshot,
        string correlationId,
        string? memberRiskProfile = null,
        string? memberId = null,
        bool capturePromptTrace = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(call2);
        ArgumentNullException.ThrowIfNull(portfolioSnapshot);

        var request = new AiCompletionRequest(
            CorrelationId: correlationId,
            Purpose: AiPurpose.PortfolioPlaybook,
            SystemInstruction: Call3PortfolioPlaybookPrompt.SystemInstruction,
            UserContent: Call3PortfolioPlaybookPrompt.BuildUserContent(call2, portfolioSnapshot, memberRiskProfile),
            ResponseSchema: Call3PortfolioPlaybookPrompt.BuildResponseSchema(),
            PromptVersion: Call3PortfolioPlaybookPrompt.PromptVersion,
            SchemaVersion: Call3PortfolioPlaybookPrompt.SchemaVersion,
            Temperature: 0.2);

        var cacheKeyMaterial = JsonSerializer.Serialize(new
        {
            MemberId = memberId,
            request.PromptVersion,
            request.SchemaVersion,
            Scenario = call2,
            RiskProfile = memberRiskProfile,
            Portfolio = new
            {
                portfolioSnapshot.TotalInvestableValue,
                portfolioSnapshot.AssetBand,
                portfolioSnapshot.DenominatorBasis,
                portfolioSnapshot.Holdings
            }
        });
        if (!string.IsNullOrWhiteSpace(memberId) &&
            cache?.TryGet<CachedPortfolioPlaybook>("portfolio-playbook", cacheKeyMaterial, out var cachedPlaybook) == true &&
            cachedPlaybook is not null)
        {
            var (cachedValidatedOutput, _) = Call3OutputValidator.ValidateAndParse(
                JsonSerializer.Serialize(cachedPlaybook.Output),
                portfolioSnapshot);
            if (cachedValidatedOutput is not null)
            {
                return new PortfolioPlaybookResult(
                    Succeeded: true,
                    Output: cachedValidatedOutput,
                    CalculatedExposures: cachedPlaybook.CalculatedExposures,
                    AiResult: AiCompletionResult.FromCache(JsonSerializer.Serialize(cachedValidatedOutput)) with
                    {
                        PromptTraces = capturePromptTrace ? [AiPromptTrace.FromRequest(request, providerAttempts: 0)] : []
                    },
                    ValidationErrors: []);
            }

            cache.Remove("portfolio-playbook", cacheKeyMaterial);
        }

        var completion = await AiValidatedCompletion.CompleteAsync(
            aiProvider,
            circuitBreaker,
            request,
            rawJson => Call3OutputValidator.ValidateAndParse(rawJson, portfolioSnapshot),
            capturePromptTrace,
            cancellationToken);
        var aiResult = completion.AiResult;
        if (!aiResult.Succeeded)
        {
            logger.LogWarning(
                "Crystal Ball Call 3 failed for correlation {CorrelationId}: {ErrorCode} - {ErrorMessage}",
                correlationId, aiResult.ErrorCode, aiResult.ErrorMessage);

            return new PortfolioPlaybookResult(
                Succeeded: false,
                Output: null,
                CalculatedExposures: [],
                AiResult: aiResult,
                ValidationErrors: completion.ValidationErrors);
        }

        var output = completion.Output;
        var validationErrors = completion.ValidationErrors;
        if (output is null)
        {
            logger.LogWarning(
                "Crystal Ball Call 3 validation failed for correlation {CorrelationId}: {Errors}",
                correlationId, string.Join("; ", validationErrors));

            return new PortfolioPlaybookResult(
                Succeeded: false,
                Output: null,
                CalculatedExposures: [],
                AiResult: aiResult,
                ValidationErrors: validationErrors);
        }

        var exposures = ExposurePriorityEngine.Calculate(output.PortfolioImpacts, portfolioSnapshot);
        if (!string.IsNullOrWhiteSpace(memberId))
        {
            cache?.Set(
                "portfolio-playbook",
                cacheKeyMaterial,
                new CachedPortfolioPlaybook(output, exposures),
                CacheLifetime);
        }

        return new PortfolioPlaybookResult(
            Succeeded: true,
            Output: output,
            CalculatedExposures: exposures,
            AiResult: aiResult,
            ValidationErrors: []);
    }
}
