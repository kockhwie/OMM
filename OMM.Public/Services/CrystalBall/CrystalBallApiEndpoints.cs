using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using OMM.Public.Data;
using OMM.Shared.CrystalBall;

namespace OMM.Public.Services.CrystalBall;

public sealed record CrystalBallSubmitApiRequest(
    string QuestionText,
    string IdempotencyKey,
    bool PortfolioAnalysisOptIn,
    bool MemberAiProcessingConsent,
    string Language = "en");

public sealed record CrystalBallClarificationApiRequest(string ClarificationText);
public sealed record CrystalBallRetryApiRequest(string IdempotencyKey);
public sealed record CrystalBallFeedbackApiRequest(int Rating, string? Comment);

public static class CrystalBallApiEndpoints
{
    public static IEndpointRouteBuilder MapCrystalBallApi(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/crystal-ball")
            .RequireAuthorization()
            .AddEndpointFilter(async (context, next) =>
            {
                var featureOptions = context.HttpContext.RequestServices
                    .GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<CrystalBallFeatureOptions>>()
                    .CurrentValue;
                if (!featureOptions.IsEnabled)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status503ServiceUnavailable,
                        title: "Crystal Ball is temporarily unavailable.");
                }

                return await next(context);
            });

        group.MapPost("/analyses", SubmitAsync);
        group.MapGet("/analyses", GetHistoryAsync);
        group.MapGet("/analyses/{analysisId:guid}", GetStatusAsync);
        group.MapGet("/analyses/{analysisId:guid}/result", GetResultAsync);
        group.MapPost("/analyses/{analysisId:guid}/clarification", SubmitClarificationAsync);
        group.MapPost("/analyses/{analysisId:guid}/retry", RetryAsync);
        group.MapPost("/analyses/{analysisId:guid}/feedback", SubmitFeedbackAsync);

        return endpoints;
    }

    private static async Task<IResult> SubmitAsync(
        CrystalBallSubmitApiRequest request,
        ICrystalBallOrchestrationService orchestrationService,
        CancellationToken cancellationToken)
    {
        var result = await orchestrationService.RunAnalysisAsync(
            new OrchestratorRequest(
                request.QuestionText,
                request.IdempotencyKey,
                request.PortfolioAnalysisOptIn,
                request.MemberAiProcessingConsent,
                request.Language),
            ct: cancellationToken);

        return ToHttpResult(result);
    }

    private static async Task<IResult> SubmitClarificationAsync(
        Guid analysisId,
        CrystalBallClarificationApiRequest request,
        ICrystalBallOrchestrationService orchestrationService,
        CancellationToken cancellationToken) =>
        ToHttpResult(await orchestrationService.SubmitClarificationAsync(
            analysisId,
            request.ClarificationText,
            ct: cancellationToken));

    private static async Task<IResult> RetryAsync(
        Guid analysisId,
        CrystalBallRetryApiRequest request,
        HttpContext httpContext,
        ICrystalBallJobService jobService,
        ICrystalBallOrchestrationService orchestrationService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 80)
        {
            return Results.BadRequest(new { message = "A valid request key is required." });
        }

        var memberId = GetMemberId(httpContext.User);
        if (memberId is null)
        {
            return Results.Unauthorized();
        }

        var analysis = await jobService.GetByIdAsync(analysisId, memberId, cancellationToken);
        if (analysis is null)
        {
            return Results.NotFound();
        }

        if (!IsRetryableStatus(analysis.Status))
        {
            return Results.Conflict(new { message = "Only failed analyses can be retried." });
        }

        var result = await orchestrationService.RunAnalysisAsync(
            new OrchestratorRequest(
                analysis.QuestionText,
                request.IdempotencyKey,
                analysis.PortfolioAnalysisOptIn,
                analysis.MemberAiProcessingConsent,
                analysis.Language,
                analysis.AnalysisId),
            ct: cancellationToken);

        return ToHttpResult(result);
    }

    private static async Task<IResult> GetStatusAsync(
        Guid analysisId,
        HttpContext httpContext,
        ICrystalBallJobService jobService,
        CancellationToken cancellationToken)
    {
        var memberId = GetMemberId(httpContext.User);
        if (memberId is null)
        {
            return Results.Unauthorized();
        }

        var analysis = await jobService.GetByIdAsync(analysisId, memberId, cancellationToken);
        return analysis is null
            ? Results.NotFound()
            : Results.Ok(new CrystalBallStatusApiResponse(
                analysis.AnalysisId,
                analysis.Status.ToString(),
                analysis.StageStatesJson,
                analysis.CreatedAt,
                analysis.CompletedAt));
    }

    private static async Task<IResult> GetHistoryAsync(
        HttpContext httpContext,
        ICrystalBallJobService jobService,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        var memberId = GetMemberId(httpContext.User);
        if (memberId is null)
        {
            return Results.Unauthorized();
        }

        var history = await jobService.GetHistoryAsync(memberId, take, cancellationToken);
        return Results.Ok(history.Select(analysis => new CrystalBallHistoryApiResponse(
            analysis.AnalysisId,
            analysis.QuestionText,
            analysis.PrimaryIntent,
            analysis.Status.ToString(),
            analysis.CreatedAt,
            analysis.CompletedAt)));
    }

    private static async Task<IResult> GetResultAsync(
        Guid analysisId,
        HttpContext httpContext,
        ICrystalBallJobService jobService,
        CancellationToken cancellationToken)
    {
        var memberId = GetMemberId(httpContext.User);
        if (memberId is null)
        {
            return Results.Unauthorized();
        }

        var analysis = await jobService.GetByIdAsync(analysisId, memberId, cancellationToken);
        if (analysis is null)
        {
            return Results.NotFound();
        }

        if (analysis.Status is not (CrystalBallJobStatus.COMPLETED or
            CrystalBallJobStatus.PARTIALLY_COMPLETED or
            CrystalBallJobStatus.AWAITING_MEMBER_CLARIFICATION))
        {
            return Results.Conflict(new CrystalBallStatusApiResponse(
                analysis.AnalysisId,
                analysis.Status.ToString(),
                analysis.StageStatesJson,
                analysis.CreatedAt,
                analysis.CompletedAt));
        }

        return Results.Ok(ToResultResponse(analysis));
    }

    private static async Task<IResult> SubmitFeedbackAsync(
        Guid analysisId,
        CrystalBallFeedbackApiRequest request,
        HttpContext httpContext,
        ICrystalBallJobService jobService,
        IDbContextFactory<ApplicationDbContext> dbContextFactory,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        if (request.Rating is < 1 or > 5 || request.Comment?.Length > 2000)
        {
            return Results.BadRequest(new { message = "Rating must be 1-5 and comments cannot exceed 2,000 characters." });
        }

        var memberId = GetMemberId(httpContext.User);
        if (memberId is null)
        {
            return Results.Unauthorized();
        }

        var analysis = await jobService.GetByIdAsync(analysisId, memberId, cancellationToken);
        if (analysis is null)
        {
            return Results.NotFound();
        }

        if (analysis.Status is not (CrystalBallJobStatus.COMPLETED or CrystalBallJobStatus.PARTIALLY_COMPLETED))
        {
            return Results.Conflict(new { message = "Feedback is available after analysis results are ready." });
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var feedback = await db.CrystalBallFeedback
            .FirstOrDefaultAsync(item => item.AnalysisId == analysisId, cancellationToken);

        if (feedback is null)
        {
            feedback = new CrystalBallFeedback
            {
                FeedbackId = Guid.NewGuid(),
                AnalysisId = analysisId
            };
            db.CrystalBallFeedback.Add(feedback);
        }

        feedback.Rating = request.Rating;
        feedback.Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        feedback.CreatedAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(cancellationToken);

        return Results.Ok(new { feedback.FeedbackId, feedback.Rating, feedback.CreatedAt });
    }

    private static IResult ToHttpResult(OrchestratorResult result)
    {
        var response = new CrystalBallOperationApiResponse(
            result.Analysis?.AnalysisId is { } id && id != Guid.Empty ? id : null,
            result.IsFeatureDisabled ? "FEATURE_DISABLED" : result.Status.ToString(),
            result.Succeeded,
            result.UserMessage,
            result.ClarifyingQuestions,
            result.IsIdempotentReplay,
            result.Analysis is null || result.Analysis.AnalysisId == Guid.Empty
                ? null
                : ToResultResponse(result.Analysis));

        var statusCode = result.IsFeatureDisabled
            ? StatusCodes.Status503ServiceUnavailable
            : result.Analysis?.Status switch
            {
                CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED or
                    CrystalBallJobStatus.FAILED_RATE_LIMITED => StatusCodes.Status429TooManyRequests,
                CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE or
                    CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE => StatusCodes.Status503ServiceUnavailable,
                CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID => StatusCodes.Status422UnprocessableEntity,
                _ when result.Analysis is null && result.UserMessage?.Contains("subscription", StringComparison.OrdinalIgnoreCase) == true
                    => StatusCodes.Status403Forbidden,
                _ when result.Analysis is null && !result.Succeeded => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status200OK
            };

        return Results.Json(response, statusCode: statusCode);
    }

    private static CrystalBallResultApiResponse ToResultResponse(CrystalBallAnalysis analysis) => new(
        analysis.AnalysisId,
        analysis.QuestionText,
        analysis.PrimaryIntent,
        analysis.ClaimStatus,
        analysis.FinancialRelevance,
        analysis.Status.ToString(),
        analysis.CreatedAt,
        analysis.CompletedAt,
        analysis.PortfolioSnapshotId,
        analysis.PortfolioSnapshotVersion,
        analysis.PortfolioSnapshotCapturedAt,
        [.. analysis.Scenarios.Select(scenario => new CrystalBallScenarioApiResponse(
            scenario.ScenarioTitle,
            scenario.ScenarioFamily,
            scenario.ScenarioVariant,
            scenario.ScenarioLabel,
            scenario.ScenarioType,
            scenario.ScenarioTypeConfidence,
            scenario.BaseCase,
            scenario.UpsideCase,
            scenario.DownsideCase,
            scenario.UnverifiedClaimPathsJson,
            scenario.TimeHorizon,
            scenario.OverallMarketImpact,
            scenario.AnalysisConfidence,
            scenario.MonitoringPlanJson,
            scenario.Disclaimer,
            [.. scenario.SectorImpacts.Select(impact => new CrystalBallSectorImpactApiResponse(
                impact.OmmSectorId,
                impact.OmmSubsectorId,
                impact.SubsectorCode,
                impact.ImpactDirection,
                impact.ImpactStrength,
                impact.OpportunityOrRisk,
                impact.TimeHorizon,
                impact.Rationale,
                impact.Confidence,
                impact.MonitoringTriggersJson))],
            [.. scenario.PortfolioImpacts
                .OrderByDescending(impact => impact.ExposurePriorityScore.HasValue)
                .ThenByDescending(impact => impact.ExposurePriorityScore)
                .Select(impact => new CrystalBallPortfolioImpactApiResponse(
                    impact.AssetIdentifierType,
                    impact.AssetIdentifier,
                    impact.AssetType,
                    impact.OmmSectorId,
                    impact.OmmSubsectorId,
                    impact.SubsectorCode,
                    ToWeightBand(impact.PortfolioWeight),
                    impact.ScenarioSensitivity,
                    impact.ImpactDirection,
                    impact.OpportunityOrRisk,
                    impact.Rationale,
                    impact.MonitoringTriggersJson,
                     impact.DataCompleteness,
                     impact.PortfolioWeight,
                     impact.ExposurePriorityScore))],
            [.. scenario.Recommendations.Select(recommendation => new CrystalBallRecommendationApiResponse(
                recommendation.RecommendationAction,
                recommendation.Confidence,
                recommendation.Rationale,
                recommendation.SuggestedAction,
                recommendation.ConditionsJson,
                recommendation.SuitabilityStatus))]))],
        [.. analysis.Sources.Select(source => new CrystalBallSourceApiResponse(
            source.SourceType,
            source.Title,
            source.Publisher,
            source.Url,
            source.RetrievedAt,
            source.Reliability,
            source.UsedFor))],
        [.. analysis.HistoricalEventReferences.Select(reference => new CrystalBallHistoricalEventApiResponse(
            reference.ReferenceKey,
            reference.EventName,
            reference.EventType,
            reference.Description,
            reference.IsVerified))]);

    private static string ToWeightBand(decimal? portfolioWeight) => portfolioWeight switch
    {
        null or <= 0m => "UNKNOWN",
        < 5m => "UNDER_5_PCT",
        < 15m => "5_TO_15_PCT",
        < 30m => "15_TO_30_PCT",
        _ => "OVER_30_PCT"
    };

    private static string? GetMemberId(ClaimsPrincipal principal) =>
        principal.Identity?.IsAuthenticated == true
            ? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            : null;

    private static bool IsRetryableStatus(CrystalBallJobStatus status) => status is
        CrystalBallJobStatus.FAILED_AI_PROVIDER_UNAVAILABLE or
        CrystalBallJobStatus.FAILED_AI_OUTPUT_INVALID or
        CrystalBallJobStatus.FAILED_DATABASE_UNAVAILABLE or
        CrystalBallJobStatus.FAILED_EXTERNAL_DATA_UNAVAILABLE or
        CrystalBallJobStatus.FAILED_BUDGET_EXCEEDED or
        CrystalBallJobStatus.FAILED_RATE_LIMITED;
}

public sealed record CrystalBallOperationApiResponse(
    Guid? AnalysisId,
    string Status,
    bool Succeeded,
    string? Message,
    IReadOnlyList<string> ClarifyingQuestions,
    bool IsIdempotentReplay,
    CrystalBallResultApiResponse? Analysis);

public sealed record CrystalBallStatusApiResponse(
    Guid AnalysisId,
    string Status,
    string StageStatesJson,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record CrystalBallHistoryApiResponse(
    Guid AnalysisId,
    string QuestionText,
    string PrimaryIntent,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record CrystalBallResultApiResponse(
    Guid AnalysisId,
    string QuestionText,
    string PrimaryIntent,
    string ClaimStatus,
    string FinancialRelevance,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    Guid? PortfolioSnapshotId,
    string? PortfolioSnapshotVersion,
    DateTimeOffset? PortfolioSnapshotCapturedAt,
    IReadOnlyList<CrystalBallScenarioApiResponse> Scenarios,
    IReadOnlyList<CrystalBallSourceApiResponse> Sources,
    IReadOnlyList<CrystalBallHistoricalEventApiResponse> HistoricalEvents);

public sealed record CrystalBallScenarioApiResponse(
    string Title,
    string? Family,
    string? Variant,
    string? Label,
    string? Type,
    decimal? TypeConfidence,
    string BaseCase,
    string? UpsideCase,
    string? DownsideCase,
    string UnverifiedClaimPathsJson,
    string TimeHorizon,
    string OverallMarketImpact,
    string AnalysisConfidence,
    string MonitoringPlanJson,
    string? Disclaimer,
    IReadOnlyList<CrystalBallSectorImpactApiResponse> SectorImpacts,
    IReadOnlyList<CrystalBallPortfolioImpactApiResponse> PortfolioImpacts,
    IReadOnlyList<CrystalBallRecommendationApiResponse> Recommendations);

public sealed record CrystalBallSectorImpactApiResponse(
    int SectorId,
    int? SubsectorId,
    string? SubsectorCode,
    string ImpactDirection,
    string ImpactStrength,
    string OpportunityOrRisk,
    string TimeHorizon,
    string Rationale,
    string Confidence,
    string MonitoringTriggersJson);

public sealed record CrystalBallPortfolioImpactApiResponse(
    string AssetIdentifierType,
    string? AssetIdentifier,
    string AssetType,
    int? SectorId,
    int? SubsectorId,
    string? SubsectorCode,
    string WeightBand,
    string? ScenarioSensitivity,
    string ImpactDirection,
    string OpportunityOrRisk,
    string? Rationale,
    string MonitoringTriggersJson,
    string DataCompleteness,
    decimal? PortfolioWeightPct,
    decimal? ExposurePriorityScore);

public sealed record CrystalBallRecommendationApiResponse(
    string Action,
    string Confidence,
    string Rationale,
    string SuggestedAction,
    string ConditionsJson,
    string SuitabilityStatus);

public sealed record CrystalBallSourceApiResponse(
    string SourceType,
    string? Title,
    string? Publisher,
    string? Url,
    DateTimeOffset RetrievedAt,
    string? Reliability,
    string? UsedFor);

public sealed record CrystalBallHistoricalEventApiResponse(
    string ReferenceKey,
    string EventName,
    string? EventType,
    string? Description,
    bool IsVerified);